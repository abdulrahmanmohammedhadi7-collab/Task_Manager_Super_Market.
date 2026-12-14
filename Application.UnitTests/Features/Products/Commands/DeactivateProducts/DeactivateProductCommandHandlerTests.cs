using System.Linq.Expressions;
using Application.Features.Products.Commands.DeactivateProducts;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Products.Commands.DeactivateProducts;

public class DeactivateProductCommandHandlerTests
{
    private readonly Mock<IProductRepository> _productRepoMock;
    private readonly Mock<IGenericRepository<InventoryBalance>> _balanceRepoMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly DeactivateProductCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 13, 0, 0);

    public DeactivateProductCommandHandlerTests()
    {
        _productRepoMock = new Mock<IProductRepository>();
        _balanceRepoMock = new Mock<IGenericRepository<InventoryBalance>>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _balanceRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>())).ReturnsAsync(false);

        _sut = new DeactivateProductCommandHandler(
            _productRepoMock.Object,
            _balanceRepoMock.Object,
            _dateTimeMock.Object,
            _userMock.Object);
    }

    // يفحص رفض التعطيل برمز 401 للمستخدم غير الصالح و404 للمنتج غير الموجود و409 للمنتج المعطّل مسبقاً
    [Fact]
    public async Task Handle_WhenInvalidUserOrMissingOrAlreadyInactive_ShouldReturnFailure()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new DeactivateProductCommand(50), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(7);

        _productRepoMock.Setup(r => r.GetByIdAsync(50)).ReturnsAsync((Product?)null);
        (await _sut.Handle(new DeactivateProductCommand(50), CancellationToken.None)).StatusCode.Should().Be(404);

        _productRepoMock.Setup(r => r.GetByIdAsync(50)).ReturnsAsync(new Product { ProductId = 50, IsActive = false });
        (await _sut.Handle(new DeactivateProductCommand(50), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص منع تعطيل المنتج برمز 409 إذا كان له رصيد مخزني غير صفري دون حفظ أي تعديل
    [Fact]
    public async Task Handle_WhenProductHasNonZeroInventoryBalance_ShouldReturn409WithoutSaving()
    {
        _productRepoMock.Setup(r => r.GetByIdAsync(50)).ReturnsAsync(new Product { ProductId = 50, IsActive = true });
        _balanceRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>())).ReturnsAsync(true);

        var result = await _sut.Handle(new DeactivateProductCommand(50), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("كميات متوفرة منه في المخزون");
        _productRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح تعطيل منتج رصيده صفراً وتحديث جميع حقول التدقيق والحفظ
    [Fact]
    public async Task Handle_WhenActiveProductHasZeroStock_ShouldDeactivateAndSave()
    {
        var product = new Product { ProductId = 50, IsActive = true };
        _productRepoMock.Setup(r => r.GetByIdAsync(50)).ReturnsAsync(product);

        var result = await _sut.Handle(new DeactivateProductCommand(50), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        product.IsActive.Should().BeFalse();
        product.DeactivatedByUserId.Should().Be(7);
        product.DeactivatedDate.Should().Be(_fixedNow);
        product.LastModified.Should().Be(_fixedNow);
        product.UserModified.Should().Be(7);
        _productRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}