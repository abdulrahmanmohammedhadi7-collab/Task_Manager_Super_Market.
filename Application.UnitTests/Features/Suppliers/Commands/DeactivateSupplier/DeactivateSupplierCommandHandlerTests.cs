using System.Linq.Expressions;
using Application.Features.Suppliers.Commands.DeactivateSuppliers;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Suppliers.Commands.DeactivateSuppliers;

public class DeactivateSupplierCommandHandlerTests
{
    private readonly Mock<ISupplierRepository> _supplierRepoMock;
    private readonly Mock<IProductRepository> _productRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly DeactivateSupplierCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 27, 11, 0, 0);

    public DeactivateSupplierCommandHandlerTests()
    {
        _supplierRepoMock = new Mock<ISupplierRepository>();
        _productRepoMock = new Mock<IProductRepository>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(false);
        _supplierRepoMock.Setup(r => r.HasAnyOutstandingBalanceAsync(It.IsAny<int>())).ReturnsAsync(false);

        _sut = new DeactivateSupplierCommandHandler(
            _supplierRepoMock.Object,
            _productRepoMock.Object,
            _userMock.Object,
            _dateTimeMock.Object);
    }

    // يفحص إرجاع 404 إذا لم يوجد المورد المطلوب تعطيله
    [Fact]
    public async Task Handle_WhenSupplierNotFound_ShouldReturn404Failure()
    {
        _supplierRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync((Supplier?)null);

        var result = await _sut.Handle(new DeactivateSupplierCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }

    // يفحص إرجاع SuccessWithNote (WasAlreadyInRequestedState = true) دون حفظ إذا كان المورد معطلاً مسبقاً
    [Fact]
    public async Task Handle_WhenSupplierAlreadyInactive_ShouldReturnSuccessWithNoteWithoutSaving()
    {
        _supplierRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Supplier { SupplierId = 10, IsActive = false });

        var result = await _sut.Handle(new DeactivateSupplierCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.WasAlreadyInRequestedState.Should().BeTrue();
        _supplierRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص منع تعطيل المورد إذا كان مرتبطاً بمنتجات نشطة
    [Fact]
    public async Task Handle_WhenSupplierHasActiveProducts_ShouldReturnFailureWithoutSaving()
    {
        _supplierRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Supplier { SupplierId = 10, IsActive = true });
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(true);

        var result = await _sut.Handle(new DeactivateSupplierCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("منتجات نشطة");
        _supplierRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص منع تعطيل المورد إذا كان رصيده المالي لا يساوي صفراً
    [Fact]
    public async Task Handle_WhenSupplierHasOutstandingBalance_ShouldReturn400WithoutSaving()
    {
        _supplierRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Supplier { SupplierId = 10, IsActive = true });
        _supplierRepoMock.Setup(r => r.HasAnyOutstandingBalanceAsync(10)).ReturnsAsync(true);

        var result = await _sut.Handle(new DeactivateSupplierCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("رصيده المالي لا يساوي صفراً");
        _supplierRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح تعطيل مورد نشط بدون منتجات وبدون رصيد مالي وتحديث حقول التدقيق والحفظ
    [Fact]
    public async Task Handle_WhenValidActiveSupplierWithZeroBalance_ShouldDeactivateAndSave()
    {
        var supplier = new Supplier { SupplierId = 10, IsActive = true };
        _supplierRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(supplier);

        var result = await _sut.Handle(new DeactivateSupplierCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        supplier.IsActive.Should().BeFalse();
        supplier.DeactivatedByUserId.Should().Be(7);
        supplier.DeactivatedDate.Should().Be(_fixedNow);
        supplier.LastModified.Should().Be(_fixedNow);
        supplier.UserModified.Should().Be(7);
        _supplierRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}