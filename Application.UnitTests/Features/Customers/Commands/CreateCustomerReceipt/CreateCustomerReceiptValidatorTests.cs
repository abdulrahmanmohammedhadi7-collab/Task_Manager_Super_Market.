using Application.Features.Customers.Commands.CreateCustomerReceipt;
using Domain.Constants;
using FluentAssertions;

namespace Application.UnitTests.Features.Customers.Commands.CreateCustomerReceipt;

public class CreateCustomerReceiptValidatorTests
{
    private readonly CreateCustomerReceiptValidator _validator = new();

    // يفحص نجاح التحقق عند إرسال سند قبض عميل صالح (نقدي أو بنكي بمرجع)
    [Fact]
    public void Validate_WhenCommandIsValid_ShouldBeValid()
    {
        _validator.Validate(CreateValidCommand()).IsValid.Should().BeTrue();
    }

    // يفحص رفض السند إذا كان IdempotencyKey فارغاً أو رقم الوردية أو العميل <= 0 أو قائمة الدفعات فارغة
    [Fact]
    public void Validate_WhenCoreFieldsAreInvalid_ShouldFail()
    {
        _validator.Validate(CreateValidCommand() with { IdempotencyKey = Guid.Empty }).IsValid.Should().BeFalse();
        _validator.Validate(CreateValidCommand() with { PeriodId = 0 }).IsValid.Should().BeFalse();
        _validator.Validate(CreateValidCommand() with { CustomerId = 0 }).IsValid.Should().BeFalse();
        _validator.Validate(CreateValidCommand() with { Payments = Array.Empty<ReceiptPaymentCommand>() }).IsValid.Should().BeFalse();
    }

    // يفحص إلزامية رقم المرجع لجميع طرق الدفع غير النقدية (تحويل بنكي / شبكة) والسماح بغيابه للكاش
    [Fact]
    public void Validate_WhenNonCashPaymentMissingReference_ShouldFailAndCashWithoutReferenceShouldPass()
    {
        var bankNoRef = CreateValidCommand() with
        {
            Payments = new[] { new ReceiptPaymentCommand(PaymentMethodConsts.BankTransfer, 4, CurrencyConsts.YER, 1_000m, null) }
        };
        var cashNoRef = CreateValidCommand() with
        {
            Payments = new[] { new ReceiptPaymentCommand(PaymentMethodConsts.Cash, 1, CurrencyConsts.YER, 1_000m, null) }
        };

        _validator.Validate(bankNoRef).IsValid.Should().BeFalse();
        _validator.Validate(cashNoRef).IsValid.Should().BeTrue();
    }

    // يفحص منع تكرار نفس رقم المرجع لنفس الطريقة والحساب داخل نفس السند (مع تجاهل المسافات وحالة الأحرف)
    [Fact]
    public void Validate_WhenDuplicateReferenceInSameReceipt_ShouldFail()
    {
        var dupCmd = CreateValidCommand() with
        {
            Payments = new[]
            {
                new ReceiptPaymentCommand(PaymentMethodConsts.BankTransfer, 4, CurrencyConsts.YER, 500m, "ref-10"),
                new ReceiptPaymentCommand(PaymentMethodConsts.BankTransfer, 4, CurrencyConsts.YER, 500m, "  REF-10  ")
            }
        };

        var result = _validator.Validate(dupCmd);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("لا يمكن تكرار نفس رقم المرجع"));
    }

    // يفحص رفض قائمة الفواتير المحددة إذا احتوت على رقم فاتورة <= 0
    [Fact]
    public void Validate_WhenSpecificInvoiceIdsContainsNonPositive_ShouldFail()
    {
        var cmd = CreateValidCommand() with { SpecificInvoiceIdsToPay = new[] { 10, 0 } };
        _validator.Validate(cmd).IsValid.Should().BeFalse();
    }

    private static CreateCustomerReceiptCommand CreateValidCommand() =>
        new(
            IdempotencyKey: Guid.NewGuid(),
            PeriodId: 5,
            CustomerId: 10,
            Notes: "سند قبض",
            Payments: new[] { new ReceiptPaymentCommand(PaymentMethodConsts.Cash, 1, CurrencyConsts.YER, 1_000m, null) },
            SpecificInvoiceIdsToPay: null);
}