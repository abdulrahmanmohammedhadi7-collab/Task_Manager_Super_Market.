using Application.Features.Inventory.Commands.AdjustInventoryStock;
using FluentAssertions;

namespace Application.UnitTests.Features.Inventory.Commands.AdjustInventoryStock;

public class AdjustInventoryStockValidatorTests
{
    private readonly AdjustInventoryStockValidator _validator = new();

    // يفحص نجاح التحقق لزيادة جردية (+) أو خصم/إتلاف (-) مع ملاحظة صالحة
    [Theory]
    [InlineData(1, 2, 5, 6, "زيادة جردية شهر مارس")]
    [InlineData(1, 2, -2.5, 7, "إتلاف منتهي الصلاحية")]
    public void Validate_WhenCommandIsValid_ShouldBeValid(int locId, int unitId, decimal qty, int reasonId, string notes)
    {
        _validator.Validate(new AdjustInventoryStockCommand(locId, unitId, qty, reasonId, notes)).IsValid.Should().BeTrue();
    }

    // يفحص رفض التسوية إذا كانت الكمية صفراً أو الموقع/الوحدة/السبب <= 0 أو الملاحظة قصيرة/فارغة/تتجاوز 300 حرف
    [Fact]
    public void Validate_WhenFieldsAreInvalid_ShouldFail()
    {
        _validator.Validate(new AdjustInventoryStockCommand(0, 2, 5m, 6, "جرد")).IsValid.Should().BeFalse();
        _validator.Validate(new AdjustInventoryStockCommand(1, 0, 5m, 6, "جرد")).IsValid.Should().BeFalse();
        _validator.Validate(new AdjustInventoryStockCommand(1, 2, 0m, 6, "جرد")).IsValid.Should().BeFalse();
        _validator.Validate(new AdjustInventoryStockCommand(1, 2, 5m, 0, "جرد")).IsValid.Should().BeFalse();
        _validator.Validate(new AdjustInventoryStockCommand(1, 2, 5m, 6, "أب")).IsValid.Should().BeFalse();
        _validator.Validate(new AdjustInventoryStockCommand(1, 2, 5m, 6, new string('م', 301))).IsValid.Should().BeFalse();
    }
}