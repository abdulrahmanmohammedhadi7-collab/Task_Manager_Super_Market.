using System.Linq.Expressions;
using Application.Features.Promotions.Commands.ReactivatePromotion;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Promotions.Commands.ReactivatePromotion;

public class ReactivatePromotionCommandHandlerTests
{
    private readonly Mock<IGenericRepository<Promotion>> _promoRepoMock;
    private readonly Mock<IGenericRepository<PromoType>> _promoTypeRepoMock;
    private readonly Mock<IGenericRepository<PromotionTarget>> _targetRepoMock;
    private readonly Mock<IPromotionCacheService> _promoCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;

    private readonly ReactivatePromotionCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 15, 0, 0);
    private const int DefaultUserId = 7;

    public ReactivatePromotionCommandHandlerTests()
    {
        _promoRepoMock = new Mock<IGenericRepository<Promotion>>();
        _promoTypeRepoMock = new Mock<IGenericRepository<PromoType>>();
        _targetRepoMock = new Mock<IGenericRepository<PromotionTarget>>();
        _promoCacheMock = new Mock<IPromotionCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        _promoTypeRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromoType, bool>>>())).ReturnsAsync(true);
        _targetRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromotionTarget, bool>>>())).ReturnsAsync(true);

        _sut = new ReactivatePromotionCommandHandler(
            _promoRepoMock.Object,
            _promoTypeRepoMock.Object,
            _targetRepoMock.Object,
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
        var result = await _sut.Handle(new ReactivatePromotionCommand(5), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص إرجاع 404 إذا لم يوجد العرض، و409 إذا كان مفعلاً بالفعل
    [Fact]
    public async Task Handle_WhenPromotionNotFoundOrAlreadyActive_ShouldReturn404Or409()
    {
        // Not Found
        _promoRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Promotion, bool>>>())).ReturnsAsync((Promotion?)null);
        (await _sut.Handle(new ReactivatePromotionCommand(5), CancellationToken.None)).StatusCode.Should().Be(404);

        // Already Active
        _promoRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Promotion, bool>>>())).ReturnsAsync(new Promotion { PromoId = 5, IsActive = true });
        (await _sut.Handle(new ReactivatePromotionCommand(5), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص رفض إعادة التفعيل برمز 400 إذا كان نوع العرض أو نطاق الاستهداف المرتبط به معطلاً حالياً
    [Theory]
    [InlineData(false, true, "نوع العرض")]
    [InlineData(true, false, "نطاق الاستهداف")]
    public async Task Handle_WhenParentTypeOrTargetIsInactive_ShouldReturn400WithoutSavingOrClearingCache(
        bool isTypeActive, bool isTargetActive, string expectedError)
    {
        // Arrange
        _promoRepoMock
            .Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Promotion, bool>>>()))
            .ReturnsAsync(new Promotion { PromoId = 5, PromoTypeId = 1, TargetId = 1, IsActive = false });

        _promoTypeRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromoType, bool>>>())).ReturnsAsync(isTypeActive);
        _targetRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromotionTarget, bool>>>())).ReturnsAsync(isTargetActive);

        // Act
        var result = await _sut.Handle(new ReactivatePromotionCommand(5), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain(expectedError);
        _promoRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص نجاح إعادة تفعيل عرض ساري المفعول وتصفير بيانات التعطيل ومسح الكاش وإرجاع رسالة النجاح العادية
    [Fact]
    public async Task Handle_WhenValidFuturePromotionReactivated_ShouldResetDeactivationFieldsClearCacheAndReturnNormalMessage()
    {
        // Arrange
        var promo = new Promotion
        {
            PromoId = 5,
            PromoTypeId = 1,
            TargetId = 1,
            IsActive = false,
            DeactivatedByUserId = 3,
            DeactivatedDate = _fixedNow.AddDays(-2),
            EndDate = _fixedNow.AddDays(10)
        };
        _promoRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Promotion, bool>>>())).ReturnsAsync(promo);

        // Act
        var result = await _sut.Handle(new ReactivatePromotionCommand(5), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        result.Message.Should().Be("تم إعادة تفعيل العرض الترويجي بنجاح.");

        promo.IsActive.Should().BeTrue();
        promo.DeactivatedByUserId.Should().BeNull();
        promo.DeactivatedDate.Should().BeNull();
        promo.LastModified.Should().Be(_fixedNow);
        promo.UserModified.Should().Be(DefaultUserId);

        _promoRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }

    // يفحص إظهار رسالة التنبيه عند إعادة تفعيل عرض تاريخ نهايته قد انتهى بالفعل (EndDate < now)
    [Fact]
    public async Task Handle_WhenExpiredPromotionReactivated_ShouldSucceedWithExpirationWarningMessage()
    {
        // Arrange
        var promo = new Promotion
        {
            PromoId = 5,
            PromoTypeId = 1,
            TargetId = 1,
            IsActive = false,
            EndDate = _fixedNow.AddDays(-1) // منتهي أمس
        };
        _promoRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Promotion, bool>>>())).ReturnsAsync(promo);

        // Act
        var result = await _sut.Handle(new ReactivatePromotionCommand(5), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Message.Should().Contain("تاريخ نهايته قد انتهى");
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }
}