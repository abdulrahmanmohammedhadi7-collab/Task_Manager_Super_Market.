using System.Linq.Expressions;
using Application.Features.Promotions.Commands.DeactivatePromotion;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Promotions.Commands.DeactivatePromotion;

public class DeactivatePromotionCommandHandlerTests
{
    private readonly Mock<IGenericRepository<Promotion>> _promoRepoMock;
    private readonly Mock<IPromotionCacheService> _promoCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;

    private readonly DeactivatePromotionCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 15, 0, 0);
    private const int DefaultUserId = 7;

    public DeactivatePromotionCommandHandlerTests()
    {
        _promoRepoMock = new Mock<IGenericRepository<Promotion>>();
        _promoCacheMock = new Mock<IPromotionCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        _sut = new DeactivatePromotionCommandHandler(
            _promoRepoMock.Object,
            _promoCacheMock.Object,
            _dateTimeMock.Object,
            _userMock.Object);
    }

    // يفحص رفض التعطيل برمز 401 إذا كان معرف المستخدم صفراً أو سالباً وعدم مسح الكاش
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401AndNotClearCache(int userId)
    {
        // Arrange
        _userMock.Setup(u => u.UserId).Returns(userId);

        // Act
        var result = await _sut.Handle(new DeactivatePromotionCommand(5), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص إرجاع 404 إذا لم يوجد العرض الترويجي المطلوب
    [Fact]
    public async Task Handle_WhenPromotionNotFound_ShouldReturn404Failure()
    {
        // Arrange
        _promoRepoMock
            .Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Promotion, bool>>>()))
            .ReturnsAsync((Promotion?)null);

        // Act
        var result = await _sut.Handle(new DeactivatePromotionCommand(5), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
        _promoRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص إرجاع 409 إذا كان العرض الترويجي معطلاً مسبقاً
    [Fact]
    public async Task Handle_WhenPromotionIsAlreadyInactive_ShouldReturn409Failure()
    {
        // Arrange
        _promoRepoMock
            .Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Promotion, bool>>>()))
            .ReturnsAsync(new Promotion { PromoId = 5, IsActive = false });

        // Act
        var result = await _sut.Handle(new DeactivatePromotionCommand(5), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("معطّل مسبقاً");
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص نجاح تعطيل عرض فعال وتحديث حقول التدقيق والحفظ ومسح الكاش فوراً
    [Fact]
    public async Task Handle_WhenActivePromotion_ShouldDeactivateSaveAndClearCache()
    {
        // Arrange
        var promo = new Promotion { PromoId = 5, IsActive = true };
        _promoRepoMock
            .Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Promotion, bool>>>()))
            .ReturnsAsync(promo);

        // Act
        var result = await _sut.Handle(new DeactivatePromotionCommand(5), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);

        promo.IsActive.Should().BeFalse();
        promo.DeactivatedByUserId.Should().Be(DefaultUserId);
        promo.DeactivatedDate.Should().Be(_fixedNow);
        promo.LastModified.Should().Be(_fixedNow);
        promo.UserModified.Should().Be(DefaultUserId);

        _promoRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }
}