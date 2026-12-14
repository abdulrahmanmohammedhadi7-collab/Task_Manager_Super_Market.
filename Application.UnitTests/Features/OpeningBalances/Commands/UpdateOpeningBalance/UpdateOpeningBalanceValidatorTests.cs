using Application.Features.OpeningBalances.Commands.UpdateOpeningBalance;
using FluentAssertions;

namespace Application.UnitTests.Features.OpeningBalances.Commands.UpdateOpeningBalance;

public class UpdateOpeningBalanceValidatorTests
{
    private readonly UpdateOpeningBalanceValidator _validator = new();

    // يفحص نجاح التحقق عند إرسال رقم رصيد صالح ومبلغ صفر أو موجب
    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, 5000)]
    public void Validate_WhenCommandIsValid_ShouldBeValid(int balanceId, decimal newAmount)
    {
        _validator.Validate(new UpdateOpeningBalanceCommand(balanceId, newAmount, null, null)).IsValid.Should().BeTrue();
    }

    // يفحص رفض الأمر إذا كان رقم الرصيد <= 0 أو المبلغ الجديد سالباً
    [Theory]
    [InlineData(0, 100)]
    [InlineData(1, -50)]
    public void Validate_WhenInvalid_ShouldFail(int balanceId, decimal newAmount)
    {
        _validator.Validate(new UpdateOpeningBalanceCommand(balanceId, newAmount, null, null)).IsValid.Should().BeFalse();
    }
}