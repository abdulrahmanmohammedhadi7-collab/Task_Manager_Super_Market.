using System.Linq.Expressions;
using Application.Features.Promotions.PromotionRules.Commands.ReactivatePromotionRule;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Promotions.PromotionRules.Commands.ReactivatePromotionRule;

public class ReactivatePromotionRuleCommandHandlerTests
{
    private readonly Mock<IGenericRepository<PromotionRule>> _ruleRepoMock;
    private readonly Mock<IGenericRepository<Promotion>> _promoRepoMock;
    private readonly Mock<IPromotionCacheService> _promoCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;

    private readonly ReactivatePromotionRuleCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 19, 30, 0);
    private const int DefaultUserId = 7;

    public ReactivatePromotionRuleCommandHandlerTests()
    {
        _ruleRepoMock = new Mock<IGenericRepository<PromotionRule>>();
        _promoRepoMock = new Mock<IGenericRepository<Promotion>>();
        _promoCacheMock = new Mock<IPromotionCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        _promoRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Promotion, bool>>>())).ReturnsAsync(true);
        _ruleRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync(false);

        _sut = new ReactivatePromotionRuleCommandHandler(
            _ruleRepoMock.Object,
            _promoRepoMock.Object,
            _promoCacheMock.Object,
            _dateTimeMock.Object,
            _userMock.Object);
    }

    // يفحص رفض إعادة التفعيل برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Fact]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new ReactivatePromotionRuleCommand(10), CancellationToken.None)).StatusCode.Should().Be(401);
    }

    // يفحص إرجاع 404 إذا لم توجد القاعدة، و409 إذا كانت مفعّلة بالفعل
    [Fact]
    public async Task Handle_WhenRuleNotFoundOrAlreadyActive_ShouldReturn404Or409()
    {
        _ruleRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync((PromotionRule?)null);
        (await _sut.Handle(new ReactivatePromotionRuleCommand(10), CancellationToken.None)).StatusCode.Should().Be(404);

        _ruleRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync(new PromotionRule { RuleId = 10, IsActive = true });
        (await _sut.Handle(new ReactivatePromotionRuleCommand(10), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص رفض التفعيل برمز 400 إذا كان العرض الأب معطلاً، وبرمز 409 عند وجود قاعدة أخرى فعالة بنفس العتبة
    [Fact]
    public async Task Handle_WhenPromoInactiveOrThresholdConflicts_ShouldReturn400Or409WithoutSaving()
    {
        _ruleRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>()))
            .ReturnsAsync(new PromotionRule { RuleId = 10, PromoId = 5, ThresholdValue = 3m, IsActive = false });

        // Promo inactive -> 400
        _promoRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Promotion, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new ReactivatePromotionRuleCommand(10), CancellationToken.None)).StatusCode.Should().Be(400);

        // Threshold conflict -> 409
        _promoRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Promotion, bool>>>())).ReturnsAsync(true);
        _ruleRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync(true);
        (await _sut.Handle(new ReactivatePromotionRuleCommand(10), CancellationToken.None)).StatusCode.Should().Be(409);

        _ruleRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص نجاح إعادة تفعيل القاعدة وتصفير بيانات التعطيل والحفظ ومسح الكاش
    [Fact]
    public async Task Handle_WhenValidInactiveRule_ShouldReactivateSaveAndClearCache()
    {
        var rule = new PromotionRule
        {
            RuleId = 10,
            PromoId = 5,
            ThresholdValue = 3m,
            IsActive = false,
            DeactivatedByUserId = 2,
            DeactivatedDate = _fixedNow.AddDays(-2)
        };
        _ruleRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync(rule);

        var result = await _sut.Handle(new ReactivatePromotionRuleCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        rule.IsActive.Should().BeTrue();
        rule.DeactivatedByUserId.Should().BeNull();
        rule.DeactivatedDate.Should().BeNull();
        rule.LastModified.Should().Be(_fixedNow);
        rule.UserModified.Should().Be(DefaultUserId);

        _ruleRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }
}