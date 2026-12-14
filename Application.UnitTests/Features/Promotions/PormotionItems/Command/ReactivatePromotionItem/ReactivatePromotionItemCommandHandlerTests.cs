using System.Linq.Expressions;
using Application.Features.Promotions.PormotionItems.Command.ReactivatePromotionItem;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Promotions.PormotionItems.Command.ReactivatePromotionItem;

public class ReactivatePromotionItemCommandHandlerTests
{
    private readonly Mock<IGenericRepository<PromotionItem>> _itemRepoMock;
    private readonly Mock<IGenericRepository<Promotion>> _promoRepoMock;
    private readonly Mock<IGenericRepository<Product>> _productRepoMock;
    private readonly Mock<IGenericRepository<Category>> _categoryRepoMock;
    private readonly Mock<IPromotionCacheService> _promoCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;

    private readonly ReactivatePromotionItemCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 17, 30, 0);
    private const int DefaultUserId = 7;

    public ReactivatePromotionItemCommandHandlerTests()
    {
        _itemRepoMock = new Mock<IGenericRepository<PromotionItem>>();
        _promoRepoMock = new Mock<IGenericRepository<Promotion>>();
        _productRepoMock = new Mock<IGenericRepository<Product>>();
        _categoryRepoMock = new Mock<IGenericRepository<Category>>();
        _promoCacheMock = new Mock<IPromotionCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        _promoRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Promotion, bool>>>())).ReturnsAsync(true);
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(true);
        _categoryRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Category, bool>>>())).ReturnsAsync(true);
        _itemRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromotionItem, bool>>>())).ReturnsAsync(false);

        _sut = new ReactivatePromotionItemCommandHandler(
            _itemRepoMock.Object,
            _promoRepoMock.Object,
            _productRepoMock.Object,
            _categoryRepoMock.Object,
            _promoCacheMock.Object,
            _dateTimeMock.Object,
            _userMock.Object);
    }

    // يفحص رفض إعادة التفعيل برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure(int userId)
    {
        // Arrange
        _userMock.Setup(u => u.UserId).Returns(userId);

        // Act
        var result = await _sut.Handle(new ReactivatePromotionItemCommand(10), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
    }

    // يفحص إرجاع 404 إذا لم يوجد العنصر، و409 إذا كان مفعلاً بالفعل
    [Fact]
    public async Task Handle_WhenItemNotFoundOrAlreadyActive_ShouldReturn404Or409()
    {
        _itemRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionItem, bool>>>())).ReturnsAsync((PromotionItem?)null);
        (await _sut.Handle(new ReactivatePromotionItemCommand(10), CancellationToken.None)).StatusCode.Should().Be(404);

        _itemRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionItem, bool>>>())).ReturnsAsync(new PromotionItem { PromoItemID = 10, IsActive = true });
        (await _sut.Handle(new ReactivatePromotionItemCommand(10), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص رفض التفعيل برمز 400 إذا كان العرض الأب معطلاً حالياً
    [Fact]
    public async Task Handle_WhenParentPromotionIsInactive_ShouldReturn400Failure()
    {
        // Arrange
        _itemRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionItem, bool>>>()))
            .ReturnsAsync(new PromotionItem { PromoItemID = 10, PromoID = 5, ProductID = 20, IsActive = false });
        _promoRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Promotion, bool>>>())).ReturnsAsync(false);

        // Act
        var result = await _sut.Handle(new ReactivatePromotionItemCommand(10), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("عرض معطّل");
    }

    // يفحص رفض التفعيل برمز 400 إذا كان المنتج المرتبط معطلاً، وبرمز 409 إذا كان مضافاً وفعالاً بالفعل في نفس العرض
    [Fact]
    public async Task Handle_WhenProductInactiveOrDuplicateActiveExists_ShouldReturn400Or409()
    {
        // Arrange
        _itemRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionItem, bool>>>()))
            .ReturnsAsync(new PromotionItem { PromoItemID = 10, PromoID = 5, ProductID = 20, IsActive = false });

        // Product inactive -> 400
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new ReactivatePromotionItemCommand(10), CancellationToken.None)).StatusCode.Should().Be(400);

        // Duplicate active -> 409
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(true);
        _itemRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromotionItem, bool>>>())).ReturnsAsync(true);
        (await _sut.Handle(new ReactivatePromotionItemCommand(10), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص رفض التفعيل برمز 400 إذا كان القسم المرتبط معطلاً، وبرمز 409 إذا كان القسم مضافاً وفعالاً بالفعل
    [Fact]
    public async Task Handle_WhenCategoryInactiveOrDuplicateActiveExists_ShouldReturn400Or409()
    {
        // Arrange
        _itemRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionItem, bool>>>()))
            .ReturnsAsync(new PromotionItem { PromoItemID = 10, PromoID = 5, CategoryID = 30, IsActive = false });

        // Category inactive -> 400
        _categoryRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Category, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new ReactivatePromotionItemCommand(10), CancellationToken.None)).StatusCode.Should().Be(400);

        // Duplicate active -> 409
        _categoryRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Category, bool>>>())).ReturnsAsync(true);
        _itemRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromotionItem, bool>>>())).ReturnsAsync(true);
        (await _sut.Handle(new ReactivatePromotionItemCommand(10), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص نجاح إعادة تفعيل عنصر عرض (منتج أو قسم) وتصفير حقول التعطيل والحفظ ومسح الكاش
    [Fact]
    public async Task Handle_WhenValidInactiveProductItem_ShouldReactivateSaveAndClearCache()
    {
        // Arrange
        var item = new PromotionItem
        {
            PromoItemID = 10,
            PromoID = 5,
            ProductID = 20,
            IsActive = false,
            DeactivatedByUserID = 3,
            DeactivatedDate = _fixedNow.AddDays(-1)
        };
        _itemRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionItem, bool>>>())).ReturnsAsync(item);

        // Act
        var result = await _sut.Handle(new ReactivatePromotionItemCommand(10), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        item.IsActive.Should().BeTrue();
        item.DeactivatedByUserID.Should().BeNull();
        item.DeactivatedDate.Should().BeNull();
        item.LastModified.Should().Be(_fixedNow);
        item.UserModified.Should().Be(DefaultUserId);

        _itemRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }
}