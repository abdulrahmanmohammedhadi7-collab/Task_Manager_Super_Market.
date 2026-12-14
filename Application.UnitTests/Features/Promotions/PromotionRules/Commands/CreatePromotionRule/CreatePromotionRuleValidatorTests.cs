using System.Linq.Expressions;
using Application.Features.Promotions.PromotionRules.Commands.CreatePromotionRule;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Promotions.PromotionRules.Commands.CreatePromotionRule;

public class CreatePromotionRuleValidatorTests
{
    private readonly Mock<IGenericRepository<PromotionRule>> _ruleRepoMock;
    private readonly CreatePromotionRuleValidator _validator;

    public CreatePromotionRuleValidatorTests()
    {
        _ruleRepoMock = new Mock<IGenericRepository<PromotionRule>>();
        _ruleRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync(false);
        _validator = new CreatePromotionRuleValidator(_ruleRepoMock.Object);
    }

    // يفحص نجاح التحقق عند إرسال قاعدة عرض صالحة وعدم وجود عتبة مكررة
    [Fact]
    public async Task ValidateAsync_WhenCommandIsValid_ShouldBeValid()
    {
        var result = await _validator.ValidateAsync(new CreatePromotionRuleCommand(5, 2m, 10m));
        result.IsValid.Should().BeTrue();
    }

    // يفحص رفض القاعدة إذا كانت هناك قاعدة فعالة بنفس الحد الأدنى للكمية في نفس العرض
    [Fact]
    public async Task ValidateAsync_WhenDuplicateActiveThresholdExists_ShouldFail()
    {
        _ruleRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PromotionRule, bool>>>())).ReturnsAsync(true);
        var result = await _validator.ValidateAsync(new CreatePromotionRuleCommand(5, 2m, 10m));
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("مسجلة مسبقاً"));
    }

    // يفحص رفض القاعدة إذا كان رقم العرض <= 0 أو العتبة سالبة أو المكافأة <= 0
    [Theory]
    [InlineData(0, 2, 10)]
    [InlineData(5, -1, 10)]
    [InlineData(5, 2, 0)]
    [InlineData(5, 2, -5)]
    public async Task ValidateAsync_WhenValuesAreInvalid_ShouldFail(int promoId, decimal threshold, decimal reward)
    {
        var result = await _validator.ValidateAsync(new CreatePromotionRuleCommand(promoId, threshold, reward));
        result.IsValid.Should().BeFalse();
    }
}