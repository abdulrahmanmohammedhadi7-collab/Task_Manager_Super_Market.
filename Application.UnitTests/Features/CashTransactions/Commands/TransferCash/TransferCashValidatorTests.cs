using Application.Features.CashTransactions.Commands.TransferCash;
using Domain.Constants;
using FluentAssertions;

namespace Application.UnitTests.Features.CashTransactions.Commands.TransferCash;

public class TransferCashValidatorTests
{
    private readonly TransferCashValidator _validator = new();

    // يفحص نجاح التحقق عند إرسال بيانات تحويل مالي صالحة بين حسابين مختلفين
    [Fact]
    public void Validate_WhenCommandIsValid_ShouldBeValid()
    {
        var cmd = new TransferCashCommand(1, 3, PaymentMethodConsts.Cash, CurrencyConsts.YER, 10_000m, 1m, PeriodId: 5);
        _validator.Validate(cmd).IsValid.Should().BeTrue();
    }

    // يفحص رفض التحويل لنفس الحساب أو بمبلغ <= 0 أو PeriodId = 0 أو سعر صرف لليمني != 1
    [Fact]
    public void Validate_WhenFieldsAreInvalid_ShouldFail()
    {
        _validator.Validate(new TransferCashCommand(3, 3, 1, 1, 1000m, 1m, null)).IsValid.Should().BeFalse(); // نفس الحساب
        _validator.Validate(new TransferCashCommand(3, 4, 1, 1, 0m, 1m, null)).IsValid.Should().BeFalse();    // مبلغ صفر
        _validator.Validate(new TransferCashCommand(3, 4, 1, 1, 1000m, 1m, 0)).IsValid.Should().BeFalse();    // PeriodId = 0
        _validator.Validate(new TransferCashCommand(3, 4, 1, CurrencyConsts.YER, 1000m, 530m, null)).IsValid.Should().BeFalse();
    }
}