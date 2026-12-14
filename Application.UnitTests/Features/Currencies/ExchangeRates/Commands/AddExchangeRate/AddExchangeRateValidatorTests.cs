using Application.Features.Currencies.ExchangeRates.Commands.AddExchangeRate;
using FluentAssertions;

namespace Application.UnitTests.Features.Currencies.ExchangeRates.Commands.AddExchangeRate;

public class AddExchangeRateValidatorTests
{
    private readonly AddExchangeRateValidator _validator = new();

    // يفحص نجاح التحقق عند إرسال عملة صالحة وسعر صرف موجب أكبر من الصفر
    [Fact]
    public void Validate_WhenCommandIsValid_ShouldBeValid()
    {
        _validator.Validate(new AddExchangeRateCommand(CurrencyId: 3, RateToLocal: 140.5m)).IsValid.Should().BeTrue();
    }

    // يفحص رفض الأمر إذا كان رقم العملة أو سعر الصرف صفراً أو سالباً
    [Theory]
    [InlineData(0, 140)]
    [InlineData(-1, 140)]
    [InlineData(3, 0)]
    [InlineData(3, -530)]
    public void Validate_WhenCurrencyIdOrRateIsInvalid_ShouldFail(int currencyId, decimal rate)
    {
        _validator.Validate(new AddExchangeRateCommand(currencyId, rate)).IsValid.Should().BeFalse();
    }
}