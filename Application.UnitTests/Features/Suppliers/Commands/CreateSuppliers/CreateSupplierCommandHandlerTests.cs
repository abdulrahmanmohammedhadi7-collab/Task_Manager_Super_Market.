using System.Linq.Expressions;
using Application.Features.Suppliers.Commands.CreateSuppliers;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Suppliers.Commands.CreateSuppliers;

public class CreateSupplierCommandHandlerTests
{
    private readonly Mock<ISupplierRepository> _supplierRepoMock;
    private readonly Mock<IGenericRepository<Currency>> _currencyRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly CreateSupplierCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 27, 9, 0, 0);

    public CreateSupplierCommandHandlerTests()
    {
        _supplierRepoMock = new Mock<ISupplierRepository>();
        _currencyRepoMock = new Mock<IGenericRepository<Currency>>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _currencyRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Currency, bool>>>())).ReturnsAsync(true);

        _sut = new CreateSupplierCommandHandler(
            _supplierRepoMock.Object,
            _currencyRepoMock.Object,
            _userMock.Object,
            _dateTimeMock.Object);
    }

    // يفحص إرجاع 404 إذا كانت العملة الافتراضية المحددة غير موجودة أو معطلة دون حفظ المورد
    [Fact]
    public async Task Handle_WhenDefaultCurrencyNotFoundOrInactive_ShouldReturn404WithoutSaving()
    {
        _currencyRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Currency, bool>>>())).ReturnsAsync(false);

        var result = await _sut.Handle(new CreateSupplierCommand("شركة الخير", "777123456", null, 99), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
        _supplierRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح إنشاء المورد برمز 201 وقص المسافات من الاسم والهاتف والملاحظات وتسجيل بيانات التدقيق
    [Fact]
    public async Task Handle_WhenValidRequest_ShouldCreateTrimmedSupplierSaveAndReturn201()
    {
        Supplier? saved = null;
        _supplierRepoMock
            .Setup(r => r.AddAsync(It.IsAny<Supplier>()))
            .Callback<Supplier>(s => { s.SupplierId = 15; saved = s; })
            .ReturnsAsync((Supplier s) => s);

        var result = await _sut.Handle(
            new CreateSupplierCommand("  شركة الخير  ", "  777123456  ", "  مورد رئيسي  ", 1),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(15);

        saved!.Name.Should().Be("شركة الخير");
        saved.Phone.Should().Be("777123456");
        saved.Notes.Should().Be("مورد رئيسي");
        saved.IsActive.Should().BeTrue();
        saved.CreatedBy.Should().Be(7);
        saved.CreatedAt.Should().Be(_fixedNow);

        _supplierRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}