using System.Linq.Expressions;
using Application.Features.Promotions.PromotionRules.Commands.UpdatePromotionRule;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Promotions.PromotionRules.Commands.UpdatePromotionRule;

public class UpdatePromotionRuleCommandHandlerTests
{
    private readonly Mock<IGenericRepository<PromotionRule>> _ruleRepoMock;
    private readonly Mock<IPromotionRepository> _promoRepoMock;
    private readonly Mock<IPromotionCacheService> _promoCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;

    private readonly UpdatePromotionRuleCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 18, 30, 0);
    private const int DefaultUserId = 7;

    public UpdatePromotionRuleCommandHandlerTests()
    {
        _ruleRepoMock = new Mock<IGenericRepository<PromotionRule>>();
        _promoRepoMock = new Mock<IPromotionRepository>();
        _promoCacheMock = new Mock<IPromotionCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        _ruleRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>()))
            .ReturnsAsync(new PromotionRule { RuleId = 10, PromoId = 5, ThresholdValue = 2m, RewardValue = 10m, IsActive = true });
        _ruleRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync(false);

        SetupPromotions(new Promotion { PromoId = 5, IsActive = true, PromoType = new PromoType { TypeName = PromoTypes.PercentDiscount } });

        _sut = new UpdatePromotionRuleCommandHandler(
            _ruleRepoMock.Object,
            _promoRepoMock.Object,
            _promoCacheMock.Object,
            _dateTimeMock.Object,
            _userMock.Object);
    }

    // يفحص رفض التعديل برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Fact]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new UpdatePromotionRuleCommand(10, 3m, 15m), CancellationToken.None)).StatusCode.Should().Be(401);
    }

    // يفحص إرجاع 404 إذا لم توجد القاعدة، و400 إذا كانت القاعدة معطلة أو العرض الأب معطلاً
    [Fact]
    public async Task Handle_WhenRuleMissingOrInactiveOrPromoInactive_ShouldReturnFailure()
    {
        _ruleRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync((PromotionRule?)null);
        (await _sut.Handle(new UpdatePromotionRuleCommand(10, 3m, 15m), CancellationToken.None)).StatusCode.Should().Be(404);

        _ruleRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync(new PromotionRule { RuleId = 10, PromoId = 5, IsActive = false });
        (await _sut.Handle(new UpdatePromotionRuleCommand(10, 3m, 15m), CancellationToken.None)).StatusCode.Should().Be(400);

        _ruleRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync(new PromotionRule { RuleId = 10, PromoId = 5, IsActive = true });
        SetupPromotions(new Promotion { PromoId = 5, IsActive = false, PromoType = new PromoType { TypeName = PromoTypes.PercentDiscount } });
        (await _sut.Handle(new UpdatePromotionRuleCommand(10, 3m, 15m), CancellationToken.None)).StatusCode.Should().Be(400);
    }

    // يفحص رفض التعديل برمز 409 إذا وُجدت قاعدة أخرى فعالة في نفس العرض بنفس الحد الأدنى للكمية
    [Fact]
    public async Task Handle_WhenDuplicateThresholdExistsOnAnotherActiveRule_ShouldReturn409Failure()
    {
        _ruleRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync(true);

        var result = await _sut.Handle(new UpdatePromotionRuleCommand(10, 5m, 20m), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        _ruleRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص رفض التعديل عند مخالفة قيود نوع العرض (نسبة > 100% أو BOGO غير صحيح/كسري)
    [Theory]
    [InlineData(PromoTypes.PercentDiscount, 2, 150)]
    [InlineData(PromoTypes.BOGO, 0, 1)]
    [InlineData(PromoTypes.BOGO, 2.5, 1)]
    public async Task Handle_WhenRuleViolatesPromoTypeConstraints_ShouldReturn400Failure(
        string promoTypeName, decimal threshold, decimal reward)
    {
        SetupPromotions(new Promotion { PromoId = 5, IsActive = true, PromoType = new PromoType { TypeName = promoTypeName } });

        var result = await _sut.Handle(new UpdatePromotionRuleCommand(10, threshold, reward), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        _ruleRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح تعديل القاعدة وتحديث حقول التدقيق والحفظ ومسح الكاش
    [Fact]
    public async Task Handle_WhenValidUpdate_ShouldUpdateSaveAndClearCache()
    {
        var rule = new PromotionRule { RuleId = 10, PromoId = 5, ThresholdValue = 2m, RewardValue = 10m, IsActive = true };
        _ruleRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync(rule);

        var result = await _sut.Handle(new UpdatePromotionRuleCommand(10, 4m, 25m), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        rule.ThresholdValue.Should().Be(4m);
        rule.RewardValue.Should().Be(25m);
        rule.LastModified.Should().Be(_fixedNow);
        rule.UserModified.Should().Be(DefaultUserId);

        _ruleRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }

    private void SetupPromotions(params Promotion[] promos)
    {
        _promoRepoMock
            .Setup(r => r.GetAsync(
                It.IsAny<Expression<Func<Promotion, bool>>>(),
                It.IsAny<Expression<Func<Promotion, It.IsAnyType>>>()))
            .Returns(new InvocationFunc(invocation =>
            {
                var predicate = ((Expression<Func<Promotion, bool>>)invocation.Arguments[0]).Compile();
                var selector = ((LambdaExpression)invocation.Arguments[1]).Compile();
                var match = promos.FirstOrDefault(predicate);

                var resultType = invocation.Method.GetGenericArguments()[0];
                object? value = match is null ? null : selector.DynamicInvoke(match);

                var fromResult = typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(resultType);
                return fromResult.Invoke(null, new[] { value })!;
            }));
    }
}