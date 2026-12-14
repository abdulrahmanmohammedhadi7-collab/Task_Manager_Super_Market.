using System.Linq.Expressions;
using Application.Features.Suppliers.Commands.ReactivateSuppliers;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Suppliers.Commands.ReactivateSuppliers;

public class ReactivateSupplierCommandHandlerTests
{
    private readonly Mock<ISupplierRepository> _supplierRepoMock;
    private readonly Mock<IGenericRepository<Currency>> _currencyRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly ReactivateSupplierCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 27, 11, 30, 0);

    public ReactivateSupplierCommandHandlerTests()
    {
        _supplierRepoMock = new Mock<ISupplierRepository>();
        _currencyRepoMock = new Mock<IGenericRepository<Currency>>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _currencyRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Currency, bool>>>())).ReturnsAsync(true);

        _sut = new ReactivateSupplierCommandHandler(
            _supplierRepoMock.Object,
            _currencyRepoMock.Object,
            _userMock.Object,
            _dateTimeMock.Object);
    }

    // يفحص إرجاع 404 إذا لم يوجد المورد، وSuccessWithNote إذا كان مفعلاً مسبقاً
    [Fact]
    public async Task Handle_WhenSupplierNotFoundOrAlreadyActive_ShouldReturn404OrSuccessWithNote()
    {
        _supplierRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync((Supplier?)null);
        (await _sut.Handle(new ReactivateSupplierCommand(10), CancellationToken.None)).StatusCode.Should().Be(404);

        _supplierRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Supplier { SupplierId = 10, IsActive = true });
        var already = await _sut.Handle(new ReactivateSupplierCommand(10), CancellationToken.None);
        already.IsSuccess.Should().BeTrue();
        already.WasAlreadyInRequestedState.Should().BeTrue();
        _supplierRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص منع إعادة تفعيل المورد إذا كانت العملة الافتراضية المرتبطة به معطّلة
    [Fact]
    public async Task Handle_WhenDefaultCurrencyIsInactive_ShouldReturnFailureWithoutSaving()
    {
        _supplierRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Supplier { SupplierId = 10, DefaultCurrencyId = 3, IsActive = false });
        _currencyRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Currency, bool>>>())).ReturnsAsync(false);

        var result = await _sut.Handle(new ReactivateSupplierCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("العملة الافتراضية");
        _supplierRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح إعادة تفعيل المورد وتصفير بيانات التعطيل وتحديث بيانات التدقيق والحفظ
    [Fact]
    public async Task Handle_WhenValidInactiveSupplier_ShouldReactivateResetDeactivationFieldsAndSave()
    {
        var supplier = new Supplier
        {
            SupplierId = 10,
            DefaultCurrencyId = 1,
            IsActive = false,
            DeactivatedByUserId = 2,
            DeactivatedDate = _fixedNow.AddDays(-5)
        };
        _supplierRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(supplier);

        var result = await _sut.Handle(new ReactivateSupplierCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        supplier.IsActive.Should().BeTrue();
        supplier.DeactivatedByUserId.Should().BeNull();
        supplier.DeactivatedDate.Should().BeNull();
        supplier.LastModified.Should().Be(_fixedNow);
        supplier.UserModified.Should().Be(7);
        _supplierRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}