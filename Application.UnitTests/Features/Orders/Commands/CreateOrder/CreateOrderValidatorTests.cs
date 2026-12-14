using Application.Features.Orders.Commands.CreateOrder;
using Domain.Constants;
using FluentValidation.TestHelper;

namespace Application.UnitTests.Features.Orders.Commands.CreateOrder;

public class CreateOrderValidatorTests
{
    private readonly CreateOrderValidator _validator = new();

    // يفحص نجاح التحقق بالكامل عندما تكون جميع بيانات أمر إنشاء الفاتورة صالحة
    [Fact]
    public void Validate_WhenCommandIsValid_ShouldNotHaveAnyValidationErrors()
    {
        // Arrange
        var command = CreateValidCommand();

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    // يفحص نجاح التحقق عند عدم إرسال دفعات (دين) وعدم إرسال عميل لأن قاعدة الدين للزبون العابر تُفحص في الهاندلر
    [Fact]
    public void Validate_WhenPaymentsAndCustomerAreNull_ShouldNotHaveAnyValidationErrors()
    {
        // Arrange
        var command = CreateValidCommand() with { CustomerId = null, Payments = null };

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    // يفحص رفض الأمر إذا كان مفتاح منع التكرار IdempotencyKey فارغاً (Guid.Empty)
    [Fact]
    public void Validate_WhenIdempotencyKeyIsEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = CreateValidCommand() with { IdempotencyKey = Guid.Empty };

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.IdempotencyKey);
    }

    // يفحص رفض الأمر إذا كان رقم الوردية صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_WhenPeriodIdIsInvalid_ShouldHaveValidationError(int periodId)
    {
        // Arrange
        var command = CreateValidCommand() with { PeriodId = periodId };

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.PeriodId);
    }

    // يفحص رفض الأمر إذا تم إرسال رقم عميل لكنه صفر أو سالب
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Validate_WhenCustomerIdIsProvidedButInvalid_ShouldHaveValidationError(int customerId)
    {
        // Arrange
        var command = CreateValidCommand() with { CustomerId = customerId };

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.CustomerId);
    }

    // يفحص رفض الأمر إذا تجاوز طول الملاحظات الحد الأقصى المسموح به (1000 حرف)
    [Fact]
    public void Validate_WhenNotesExceedMaxLength_ShouldHaveValidationError()
    {
        // Arrange
        var command = CreateValidCommand() with { Notes = new string('أ', 1001) };

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Notes);
    }

    // يفحص رفض الفاتورة عند تكرار نفس رقم المرجع لنفس طريقة الدفع ونفس الحساب (حتى مع وجود مسافات)
    [Fact]
    public void Validate_WhenDuplicateReferenceNumberForSameMethodAndAccount_ShouldHaveValidationError()
    {
        // Arrange
        var payments = new List<CreateOrderPaymentCommand>
        {
            new(PaymentMethodConsts.BankTransfer, AccountId: 4, CurrencyId: CurrencyConsts.YER, Amount: 1000m, ReferenceNumber: "REF-100", Notes: null),
            new(PaymentMethodConsts.BankTransfer, AccountId: 4, CurrencyId: CurrencyConsts.YER, Amount: 2000m, ReferenceNumber: "  REF-100  ", Notes: null)
        };
        var command = CreateValidCommand() with { Payments = payments };

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Payments);
    }

    // يفحص السماح بنفس رقم المرجع إذا كان على حسابين بنكيين مختلفين داخل نفس الفاتورة
    [Fact]
    public void Validate_WhenSameReferenceNumberUsedOnDifferentAccounts_ShouldNotHaveValidationError()
    {
        // Arrange
        var payments = new List<CreateOrderPaymentCommand>
        {
            new(PaymentMethodConsts.BankTransfer, AccountId: 4, CurrencyId: CurrencyConsts.YER, Amount: 1000m, ReferenceNumber: "REF-100", Notes: null),
            new(PaymentMethodConsts.BankTransfer, AccountId: 5, CurrencyId: CurrencyConsts.YER, Amount: 2000m, ReferenceNumber: "REF-100", Notes: null)
        };
        var command = CreateValidCommand() with { Payments = payments };

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    // يفحص رفض الأمر إذا كانت سلة المشتريات فارغة بدون أي أصناف
    [Fact]
    public void Validate_WhenDetailsIsEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = CreateValidCommand() with { Details = new List<CreateOrderDetailCommand>() };

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Details);
    }

    // يفحص رفض صنف في السلة إذا كان رقم الوحدة صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Validate_WhenDetailUnitIdIsInvalid_ShouldHaveValidationError(int unitId)
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Details = new List<CreateOrderDetailCommand> { new(UnitId: unitId, Quantity: 1m) }
        };

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor("Details[0].UnitId");
    }

    // يفحص رفض صنف في السلة إذا كانت الكمية المباعة صفراً أو سالبة
    [Theory]
    [InlineData(0)]
    [InlineData(-2.5)]
    public void Validate_WhenDetailQuantityIsInvalid_ShouldHaveValidationError(decimal quantity)
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Details = new List<CreateOrderDetailCommand> { new(UnitId: 1, Quantity: quantity) }
        };

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor("Details[0].Quantity");
    }

    // يفحص رفض دفعة مالية إذا كان المبلغ المدفوع صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Validate_WhenPaymentAmountIsInvalid_ShouldHaveValidationError(decimal amount)
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Payments = new List<CreateOrderPaymentCommand>
            {
                new(PaymentMethodConsts.Cash, AccountId: 1, CurrencyId: CurrencyConsts.YER, Amount: amount, ReferenceNumber: null, Notes: null)
            }
        };

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor("Payments[0].Amount");
    }

    // يفحص رفض دفعة مالية إذا تجاوز رقم المرجع 100 حرف
    [Fact]
    public void Validate_WhenPaymentReferenceExceeds100Chars_ShouldHaveValidationError()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Payments = new List<CreateOrderPaymentCommand>
            {
                new(PaymentMethodConsts.BankTransfer, AccountId: 4, CurrencyId: CurrencyConsts.YER, Amount: 500m, ReferenceNumber: new string('R', 101), Notes: null)
            }
        };

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor("Payments[0].ReferenceNumber");
    }

    #region Helper

    private static CreateOrderCommand CreateValidCommand() =>
        new(
            IdempotencyKey: Guid.NewGuid(),
            PeriodId: 1,
            CustomerId: 10,
            Notes: "فاتورة تجريبية",
            Details: new List<CreateOrderDetailCommand> { new(UnitId: 1, Quantity: 2m) },
            Payments: new List<CreateOrderPaymentCommand>
            {
                new(PaymentMethodConsts.Cash, AccountId: 1, CurrencyId: CurrencyConsts.YER, Amount: 1000m, ReferenceNumber: null, Notes: null)
            });

    #endregion
}