using System.Linq.Expressions;
using Application.Features.Promotions.PormotionItems.Command.DeactivatePromotionItem;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Promotions.PormotionItems.Command.DeactivatePromotionItem;

public class DeactivatePromotionItemCommandHandlerTests
{
    private readonly Mock<IGenericRepository<PromotionItem>> _itemRepoMock;
    private readonly Mock<IPromotionCacheService> _promoCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;

    private readonly DeactivatePromotionItemCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 17, 0, 0);
    private const int DefaultUserId = 7;

    public DeactivatePromotionItemCommandHandlerTests()
    {
        _itemRepoMock = new Mock<IGenericRepository<PromotionItem>>();
        _promoCacheMock = new Mock<IPromotionCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        _sut = new DeactivatePromotionItemCommandHandler(
            _itemRepoMock.Object,
            _promoCacheMock.Object,
            _dateTimeMock.Object,
            _userMock.Object);
    }

    // يفحص رفض التعطيل برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure(int userId)
    {
        // Arrange
        _userMock.Setup(u => u.UserId).Returns(userId);

        // Act
        var result = await _sut.Handle(new DeactivatePromotionItemCommand(10), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص إرجاع 404 إذا لم يوجد عنصر العرض، و409 إذا كان معطلاً مسبقاً
    [Fact]
    public async Task Handle_WhenItemNotFoundOrAlreadyInactive_ShouldReturn404Or409()
    {
        // Not Found
        _itemRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionItem, bool>>>())).ReturnsAsync((PromotionItem?)null);
        (await _sut.Handle(new DeactivatePromotionItemCommand(10), CancellationToken.None)).StatusCode.Should().Be(404);

        // Already Inactive
        _itemRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionItem, bool>>>())).ReturnsAsync(new PromotionItem { PromoItemID = 10, IsActive = false });
        (await _sut.Handle(new DeactivatePromotionItemCommand(10), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص منع إزالة العنصر الفعال الوحيد في العرض برمز 409 دون حفظ أو مسح الكاش
    [Fact]
    public async Task Handle_WhenItemIsTheOnlyActiveItemInPromotion_ShouldReturn409WithoutSaving()
    {
        // Arrange
        _itemRepoMock
            .Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionItem, bool>>>()))
            .ReturnsAsync(new PromotionItem { PromoItemID = 10, PromoID = 5, IsActive = true });

        _itemRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromotionItem, bool>>>()))
            .ReturnsAsync(false); // لا يوجد عنصر فعال آخر

        // Act
        var result = await _sut.Handle(new DeactivatePromotionItemCommand(10), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("العنصر الفعال الوحيد");
        _itemRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص نجاح إزالة العنصر عند وجود عنصر فعال آخر في العرض وتحديث بيانات التدقيق ومسح الكاش
    [Fact]
    public async Task Handle_WhenAnotherActiveItemExists_ShouldDeactivateSaveAndClearCache()
    {
        // Arrange
        var item = new PromotionItem { PromoItemID = 10, PromoID = 5, IsActive = true };
        _itemRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionItem, bool>>>())).ReturnsAsync(item);
        _itemRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromotionItem, bool>>>())).ReturnsAsync(true);

        // Act
        var result = await _sut.Handle(new DeactivatePromotionItemCommand(10), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        item.IsActive.Should().BeFalse();
        item.DeactivatedByUserID.Should().Be(DefaultUserId);
        item.DeactivatedDate.Should().Be(_fixedNow);
        item.LastModified.Should().Be(_fixedNow);
        item.UserModified.Should().Be(DefaultUserId);

        _itemRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }
}