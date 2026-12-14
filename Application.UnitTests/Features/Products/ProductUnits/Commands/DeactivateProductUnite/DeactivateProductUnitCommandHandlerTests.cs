using System.Linq.Expressions;
using Application.Features.Products.ProductUnits.Commands.DeactivateProductUnite;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Products.ProductUnits.Commands.DeactivateProductUnite;

public class DeactivateProductUnitCommandHandlerTests
{
    private readonly Mock<IGenericRepository<ProductUnit>> _unitRepoMock;
    private readonly Mock<IProductRepository> _productRepoMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly DeactivateProductUnitCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 15, 0, 0);

    public DeactivateProductUnitCommandHandlerTests()
    {
        _unitRepoMock = new Mock<IGenericRepository<ProductUnit>>();
        _productRepoMock = new Mock<IProductRepository>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(true);

        _sut = new DeactivateProductUnitCommandHandler(
            _unitRepoMock.Object, _productRepoMock.Object, _dateTimeMock.Object, _userMock.Object);
    }

    // يفحص رفض التعطيل برمز 401/404/409 عند مستخدم غير صالح أو وحدة غير موجودة أو معطلة مسبقاً
    [Fact]
    public async Task Handle_WhenInvalidUserOrMissingOrAlreadyInactive_ShouldReturnFailure()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new DeactivateProductUnitCommand(10), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(7);

        _unitRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync((ProductUnit?)null);
        (await _sut.Handle(new DeactivateProductUnitCommand(10), CancellationToken.None)).StatusCode.Should().Be(404);

        _unitRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new ProductUnit { UnitId = 10, IsActive = false });
        (await _sut.Handle(new DeactivateProductUnitCommand(10), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص منع تعطيل الوحدة الأساسية (معامل 1) برمز 409 ما دام المنتج الأب فعالاً
    [Fact]
    public async Task Handle_WhenBaseUnitOfActiveProduct_ShouldReturn409WithoutSaving()
    {
        _unitRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new ProductUnit { UnitId = 1, ProductId = 50, PiecesPerUnit = 1m, IsActive = true });
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(true);

        var result = await _sut.Handle(new DeactivateProductUnitCommand(1), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("الوحدة الأساسية");
        _unitRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح تعطيل وحدة فرعية (مثل كرتون معامل 12) دون فحص المنتج الأب وتحديث بيانات التدقيق والحفظ
    [Fact]
    public async Task Handle_WhenSecondaryUnit_ShouldDeactivateAndSave()
    {
        var carton = new ProductUnit { UnitId = 2, ProductId = 50, PiecesPerUnit = 12m, IsActive = true };
        _unitRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(carton);

        var result = await _sut.Handle(new DeactivateProductUnitCommand(2), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        carton.IsActive.Should().BeFalse();
        carton.DeactivatedByUserId.Should().Be(7);
        carton.DeactivatedDate.Should().Be(_fixedNow);
        _productRepoMock.Verify(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>()), Times.Never);
        _unitRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}