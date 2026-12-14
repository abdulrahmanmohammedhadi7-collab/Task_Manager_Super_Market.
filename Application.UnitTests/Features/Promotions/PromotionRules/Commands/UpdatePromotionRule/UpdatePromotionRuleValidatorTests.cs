using Application.Features.Promotions.PromotionRules.Commands.UpdatePromotionRule;
using FluentAssertions;

namespace Application.UnitTests.Features.Promotions.PromotionRules.Commands.UpdatePromotionRule;

public class UpdatePromotionRuleValidatorTests
{
    private readonly UpdatePromotionRuleValidator _validator = new();

    // يفحص نجاح التحقق عند إرسال بيانات تعديل قاعدة عرض صالحة
    [Fact]
    public void Validate_WhenCommandIsValid_ShouldBeValid()
    {
        _validator.Validate(new UpdatePromotionRuleCommand(10, 2m, 15m)).IsValid.Should().BeTrue();
    }

    // يفحص رفض التعديل إذا كان رقم القاعدة <= 0 أو العتبة سالبة أو المكافأة <= 0
    [Theory]
    [InlineData(0, 2, 15)]
    [InlineData(10, -1, 15)]
    [InlineData(10, 2, 0)]
    public void Validate_WhenFieldsAreInvalid_ShouldFail(int ruleId, decimal threshold, decimal reward)
    {
        _validator.Validate(new UpdatePromotionRuleCommand(ruleId, threshold, reward)).IsValid.Should().BeFalse();
    }
}