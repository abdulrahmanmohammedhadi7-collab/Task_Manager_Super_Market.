using System.Linq.Expressions;
using Application.Features.Suppliers.Commands.UpdateSuppliers;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Suppliers.Commands.UpdateSuppliers;

public class UpdateSupplierCommandHandlerTests
{
    private readonly Mock<ISupplierRepository> _supplierRepoMock;
    private readonly Mock<IGenericRepository<Currency>> _currencyRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly UpdateSupplierCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 27, 10, 0, 0);

    public UpdateSupplierCommandHandlerTests()
    {
        _supplierRepoMock = new Mock<ISupplierRepository>();
        _currencyRepoMock = new Mock<IGenericRepository<Currency>>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _currencyRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Currency, bool>>>())).ReturnsAsync(true);

        _sut = new UpdateSupplierCommandHandler(
            _supplierRepoMock.Object,
            _currencyRepoMock.Object,
            _userMock.Object,
            _dateTimeMock.Object);
    }

    // يفحص إرجاع 404 إذا لم يوجد المورد، و400 إذا كان المورد معطلاً
    [Fact]
    public async Task Handle_WhenSupplierNotFoundOrInactive_ShouldReturnFailure()
    {
        _supplierRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync((Supplier?)null);
        (await _sut.Handle(new UpdateSupplierCommand(10, "جديد", null, null, 1), CancellationToken.None)).StatusCode.Should().Be(404);

        _supplierRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Supplier { SupplierId = 10, IsActive = false });
        (await _sut.Handle(new UpdateSupplierCommand(10, "جديد", null, null, 1), CancellationToken.None)).IsSuccess.Should().BeFalse();
    }

    // يفحص رفض التعديل برمز 404 عند تغيير العملة إلى عملة غير موجودة أو معطلة
    [Fact]
    public async Task Handle_WhenChangingToInactiveCurrency_ShouldReturn404WithoutSaving()
    {
        _supplierRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Supplier { SupplierId = 10, DefaultCurrencyId = 1, IsActive = true });
        _currencyRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Currency, bool>>>())).ReturnsAsync(false);

        var result = await _sut.Handle(new UpdateSupplierCommand(10, "مورد معدل", null, null, DefaultCurrencyId: 3), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
        _supplierRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح التعديل دون استعلام جدول العملات إذا لم تتغير العملة الافتراضية، مع قص المسافات وتحديث التدقيق
    [Fact]
    public async Task Handle_WhenCurrencyUnchanged_ShouldUpdateWithoutQueryingCurrencyRepo()
    {
        var supplier = new Supplier { SupplierId = 10, Name = "قديم", DefaultCurrencyId = 1, IsActive = true };
        _supplierRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(supplier);

        var result = await _sut.Handle(new UpdateSupplierCommand(10, "  مورد جديد  ", "  777000111  ", "   ", 1), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        supplier.Name.Should().Be("مورد جديد");
        supplier.Phone.Should().Be("777000111");
        supplier.Notes.Should().BeNull();
        supplier.LastModified.Should().Be(_fixedNow);
        supplier.UserModified.Should().Be(7);

        _currencyRepoMock.Verify(r => r.AnyAsync(It.IsAny<Expression<Func<Currency, bool>>>()), Times.Never);
        _supplierRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}