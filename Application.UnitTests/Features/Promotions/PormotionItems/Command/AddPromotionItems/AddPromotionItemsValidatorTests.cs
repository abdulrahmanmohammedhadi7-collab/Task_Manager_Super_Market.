using Application.Features.Promotions.PormotionItems.Command.AddPromotionItems;
using FluentAssertions;

namespace Application.UnitTests.Features.Promotions.PormotionItems.Command.AddPromotionItems;

public class AddPromotionItemsValidatorTests
{
    private readonly AddPromotionItemsValidator _validator = new();

    // يفحص نجاح التحقق عند إرسال رقم عرض صالح وقائمة عناصر فريدة وصالحة
    [Fact]
    public void Validate_WhenCommandIsValid_ShouldBeValid()
    {
        // Arrange
        var command = new AddPromotionItemsCommand(PromoId: 5, TargetItemIds: new[] { 10, 11 });

        // Act & Assert
        _validator.Validate(command).IsValid.Should().BeTrue();
    }

    // يفحص رفض الأمر إذا كان رقم العرض صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void Validate_WhenPromoIdIsInvalid_ShouldFailOnPromoId(int promoId)
    {
        // Arrange
        var command = new AddPromotionItemsCommand(promoId, new[] { 10 });

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(AddPromotionItemsCommand.PromoId));
    }

    // يفحص رفض الأمر إذا كانت قائمة العناصر فارغة أو تحتوي على أرقام مكررة أو أرقام <= 0
    [Fact]
    public void Validate_WhenTargetItemIdsAreEmptyDuplicatedOrInvalid_ShouldFail()
    {
        // Arrange
        var emptyCmd = new AddPromotionItemsCommand(5, Array.Empty<int>());
        var dupCmd = new AddPromotionItemsCommand(5, new[] { 10, 10 });
        var zeroCmd = new AddPromotionItemsCommand(5, new[] { 10, 0 });

        // Act & Assert
        _validator.Validate(emptyCmd).IsValid.Should().BeFalse();
        _validator.Validate(dupCmd).Errors.Should().Contain(e => e.PropertyName == nameof(AddPromotionItemsCommand.TargetItemIds));
        _validator.Validate(zeroCmd).IsValid.Should().BeFalse();
    }
}