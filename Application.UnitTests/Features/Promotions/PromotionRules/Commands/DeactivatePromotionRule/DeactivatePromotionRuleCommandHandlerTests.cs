using System.Linq.Expressions;
using Application.Features.Promotions.PromotionRules.Commands.DeactivatePromotionRule;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Promotions.PromotionRules.Commands.DeactivatePromotionRule;

public class DeactivatePromotionRuleCommandHandlerTests
{
    private readonly Mock<IGenericRepository<PromotionRule>> _ruleRepoMock;
    private readonly Mock<IPromotionCacheService> _promoCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;

    private readonly DeactivatePromotionRuleCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 19, 0, 0);
    private const int DefaultUserId = 7;

    public DeactivatePromotionRuleCommandHandlerTests()
    {
        _ruleRepoMock = new Mock<IGenericRepository<PromotionRule>>();
        _promoCacheMock = new Mock<IPromotionCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        _sut = new DeactivatePromotionRuleCommandHandler(
            _ruleRepoMock.Object,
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
        _userMock.Setup(u => u.UserId).Returns(userId);
        (await _sut.Handle(new DeactivatePromotionRuleCommand(10), CancellationToken.None)).StatusCode.Should().Be(401);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص إرجاع 404 إذا لم توجد القاعدة، و409 إذا كانت معطّلة مسبقاً
    [Fact]
    public async Task Handle_WhenRuleNotFoundOrAlreadyInactive_ShouldReturn404Or409()
    {
        _ruleRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync((PromotionRule?)null);
        (await _sut.Handle(new DeactivatePromotionRuleCommand(10), CancellationToken.None)).StatusCode.Should().Be(404);

        _ruleRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync(new PromotionRule { RuleId = 10, IsActive = false });
        (await _sut.Handle(new DeactivatePromotionRuleCommand(10), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص منع تعطيل القاعدة الفعالة الوحيدة في العرض برمز 409 دون حفظ أو مسح الكاش
    [Fact]
    public async Task Handle_WhenRuleIsTheOnlyActiveRuleInPromotion_ShouldReturn409WithoutSaving()
    {
        _ruleRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>()))
            .ReturnsAsync(new PromotionRule { RuleId = 10, PromoId = 5, IsActive = true });
        _ruleRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync(false);

        var result = await _sut.Handle(new DeactivatePromotionRuleCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("القاعدة الفعالة الوحيدة");
        _ruleRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص نجاح تعطيل القاعدة عند وجود قاعدة فعالة أخرى وتحديث حقول التدقيق والحفظ ومسح الكاش
    [Fact]
    public async Task Handle_WhenAnotherActiveRuleExists_ShouldDeactivateSaveAndClearCache()
    {
        var rule = new PromotionRule { RuleId = 10, PromoId = 5, IsActive = true };
        _ruleRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync(rule);
        _ruleRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync(true);

        var result = await _sut.Handle(new DeactivatePromotionRuleCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        rule.IsActive.Should().BeFalse();
        rule.DeactivatedByUserId.Should().Be(DefaultUserId);
        rule.DeactivatedDate.Should().Be(_fixedNow);
        rule.LastModified.Should().Be(_fixedNow);
        rule.UserModified.Should().Be(DefaultUserId);

        _ruleRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }
}