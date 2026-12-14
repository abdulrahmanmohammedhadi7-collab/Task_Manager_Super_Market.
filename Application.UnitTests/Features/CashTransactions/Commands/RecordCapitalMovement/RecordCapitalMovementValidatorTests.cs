using Application.Features.CashTransactions.Commands.RecordCapitalMovement;
using Domain.Constants;
using FluentAssertions;

namespace Application.UnitTests.Features.CashTransactions.Commands.RecordCapitalMovement;

public class RecordCapitalMovementValidatorTests
{
    private readonly RecordCapitalMovementValidator _validator = new();

    // يفحص نجاح التحقق عند إرسال بيانات حركة رأس مال صالحة (إيداع أو سحب)
    [Fact]
    public void Validate_WhenCommandIsValid_ShouldBeValid()
    {
        var cmd = new RecordCapitalMovementCommand(3, PaymentMethodConsts.Cash, CurrencyConsts.YER, 50_000m, 1m, IsDeposit: true, PeriodId: null, Notes: "إيداع رأس مال إضافي");
        _validator.Validate(cmd).IsValid.Should().BeTrue();
    }

    // يفحص رفض الأمر عند إرسال مبلغ <= 0 أو بيان فارغ/قصير أو PeriodId = 0 أو سعر صرف لليمني != 1
    [Fact]
    public void Validate_WhenFieldsAreInvalid_ShouldFail()
    {
        _validator.Validate(new RecordCapitalMovementCommand(3, 1, 1, 0m, 1m, true, null, Notes: "إيداع")).IsValid.Should().BeFalse();
        _validator.Validate(new RecordCapitalMovementCommand(3, 1, 1, 1000m, 1m, true, null, Notes: "أب")).IsValid.Should().BeFalse();
        _validator.Validate(new RecordCapitalMovementCommand(3, 1, 1, 1000m, 1m, true, PeriodId: 0, Notes: "إيداع")).IsValid.Should().BeFalse();
        _validator.Validate(new RecordCapitalMovementCommand(3, 1, CurrencyConsts.YER, 1000m, 530m, true, null, Notes: "إيداع")).IsValid.Should().BeFalse();
    }
}