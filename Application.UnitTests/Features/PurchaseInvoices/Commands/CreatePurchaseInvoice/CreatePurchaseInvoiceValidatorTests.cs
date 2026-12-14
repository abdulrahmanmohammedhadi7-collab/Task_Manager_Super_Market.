using System.Linq.Expressions;
using Application.Features.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.PurchaseInvoices.Commands.CreatePurchaseInvoice;

public class CreatePurchaseInvoiceValidatorTests
{
    private readonly Mock<IPurchaseInvoiceRepository> _invoiceRepoMock;
    private readonly Mock<IGenericRepository<CashTransaction>> _cashRepoMock;
    private readonly CreatePurchaseInvoiceValidator _validator;

    public CreatePurchaseInvoiceValidatorTests()
    {
        _invoiceRepoMock = new Mock<IPurchaseInvoiceRepository>();
        _cashRepoMock = new Mock<IGenericRepository<CashTransaction>>();

        // التجهيز الافتراضي: لا توجد أرقام مكررة في قاعدة البيانات
        _invoiceRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PurchaseInvoice, bool>>>()))
            .ReturnsAsync(false);

        _cashRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>()))
            .ReturnsAsync(false);

        _validator = new CreatePurchaseInvoiceValidator(_invoiceRepoMock.Object, _cashRepoMock.Object);
    }

    // يفحص نجاح التحقق بالكامل عند إرسال فاتورة مشتريات صالحة بجميع تفاصيلها ودفعاتها
    [Fact]
    public async Task ValidateAsync_WhenCommandIsValid_ShouldBeValid()
    {
        // Arrange
        var command = CreateValidCommand();

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }

    // يفحص رفض الأمر إذا كان مفتاح منع التكرار IdempotencyKey فارغاً
    [Fact]
    public async Task ValidateAsync_WhenIdempotencyKeyIsEmpty_ShouldFailOnIdempotencyKey()
    {
        // Arrange
        var command = CreateValidCommand() with { IdempotencyKey = Guid.Empty };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreatePurchaseInvoiceCommand.IdempotencyKey));
    }

    // يفحص رفض الأمر إذا تم إرسال رقم وردية (PeriodId) يساوي صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task ValidateAsync_WhenPeriodIdIsProvidedButInvalid_ShouldFailOnPeriodId(int periodId)
    {
        // Arrange
        var command = CreateValidCommand() with { PeriodId = periodId };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreatePurchaseInvoiceCommand.PeriodId));
    }

    // يفحص رفض الأمر إذا كانت العملة يمنياً (YER) وتم تمرير سعر صرف مختلف عن 1
    [Fact]
    public async Task ValidateAsync_WhenCurrencyIsYERAndExchangeRateIsNot1_ShouldFail()
    {
        // Arrange
        var command = CreateValidCommand() with { CurrencyId = CurrencyConsts.YER, ExchangeRate = 530m };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("اليمني"));
    }

    // يفحص رفض رقم فاتورة المورد إذا احتوى على مسافات مزدوجة أو تجاوز 50 حرفاً
    [Theory]
    [InlineData("SUP  100")] // مسافات مزدوجة
    [InlineData("123456789012345678901234567890123456789012345678901")] // 51 حرفاً
    public async Task ValidateAsync_WhenSupplierInvoiceNoFormatIsInvalid_ShouldFailOnSupplierInvoiceNo(string supplierInvNo)
    {
        // Arrange
        var command = CreateValidCommand() with { SupplierInvoiceNo = supplierInvNo };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreatePurchaseInvoiceCommand.SupplierInvoiceNo));
    }

    // يفحص رفض رقم فاتورة المورد إذا كان مسجلاً مسبقاً لنفس المورد في قاعدة البيانات
    [Fact]
    public async Task ValidateAsync_WhenSupplierInvoiceNoAlreadyExistsForSupplier_ShouldFail()
    {
        // Arrange
        _invoiceRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PurchaseInvoice, bool>>>()))
            .ReturnsAsync(true);

        var command = CreateValidCommand() with { SupplierInvoiceNo = "SUP-900" };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("مسجل مسبقاً"));
    }

    // يفحص منع تكرار نفس (رقم الوحدة + تاريخ الانتهاء) في نفس الفاتورة، والسماح به إذا اختلف تاريخ الانتهاء
    [Fact]
    public async Task ValidateAsync_WhenSameUnitHasDuplicateExpiryDate_ShouldFailAndWhenDifferentExpiryShouldPass()
    {
        // Arrange
        var expiry1 = new DateOnly(2027, 1, 1);
        var expiry2 = new DateOnly(2027, 6, 1);

        var duplicateCmd = CreateValidCommand() with
        {
            Items = new[]
            {
                new CreatePurchaseInvoiceItemDto(1, 2m, 0m, 500m, 0m, 0m, expiry1),
                new CreatePurchaseInvoiceItemDto(1, 3m, 0m, 500m, 0m, 0m, expiry1)
            }
        };

        var distinctExpiryCmd = CreateValidCommand() with
        {
            Items = new[]
            {
                new CreatePurchaseInvoiceItemDto(1, 2m, 0m, 500m, 0m, 0m, expiry1),
                new CreatePurchaseInvoiceItemDto(1, 3m, 0m, 500m, 0m, 0m, expiry2)
            }
        };

        // Act
        var duplicateResult = await _validator.ValidateAsync(duplicateCmd);
        var distinctResult = await _validator.ValidateAsync(distinctExpiryCmd);

        // Assert
        duplicateResult.IsValid.Should().BeFalse();
        duplicateResult.Errors.Should().Contain(e => e.PropertyName == nameof(CreatePurchaseInvoiceCommand.Items));
        distinctResult.IsValid.Should().BeTrue();
    }

    // يفحص رفض سطر الفاتورة إذا تجاوز الخصم إجمالي قيمة السطر (الكمية × السعر)
    [Fact]
    public async Task ValidateAsync_WhenItemDiscountExceedsLineGross_ShouldFailOnItemDiscountAmount()
    {
        // Arrange: 2 × 500 = 1,000 والخصم 1,200
        var command = CreateValidCommand() with
        {
            Items = new[] { new CreatePurchaseInvoiceItemDto(1, 2m, 0m, 500m, DiscountAmount: 1_200m, TaxPercentage: 0m) }
        };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Items[0].DiscountAmount");
    }

    // يفحص رفض تكرار نفس رقم المرجع لنفس الحساب وطريقة الدفع داخل نفس الطلب (مع تجاهل المسافات وحالة الأحرف)
    [Fact]
    public async Task ValidateAsync_WhenDuplicateReferenceInsidePayments_ShouldFailOnPayments()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Payments = new[]
            {
                new CreatePurchasePaymentItemDto(PaymentMethodConsts.BankTransfer, 4, 500m, "tr-10"),
                new CreatePurchasePaymentItemDto(PaymentMethodConsts.BankTransfer, 4, 500m, "  TR-10  ")
            }
        };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreatePurchaseInvoiceCommand.Payments));
    }

    // يفحص رفض الدفعة إذا كان رقم المرجع المالي مستخدماً مسبقاً في قاعدة البيانات
    [Fact]
    public async Task ValidateAsync_WhenPaymentReferenceAlreadyExistsInDatabase_ShouldFail()
    {
        // Arrange
        _cashRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>()))
            .ReturnsAsync(true);

        var command = CreateValidCommand() with
        {
            Payments = new[] { new CreatePurchasePaymentItemDto(PaymentMethodConsts.BankTransfer, 4, 1_000m, "TR-999") }
        };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("مستخدم مسبقاً"));
    }

    #region Helper

    private static CreatePurchaseInvoiceCommand CreateValidCommand() =>
        new(
            IdempotencyKey: Guid.NewGuid(),
            InvoiceTypeId: 1,
            SupplierId: 10,
            LocationId: 1,
            CurrencyId: CurrencyConsts.YER,
            ExchangeRate: 1m,
            PeriodId: null,
            SupplierInvoiceNo: "SUP-001",
            Notes: "فاتورة مشتريات",
            Items: new[] { new CreatePurchaseInvoiceItemDto(1, 2m, 0m, 500m, 0m, 0m) },
            Payments: new[] { new CreatePurchasePaymentItemDto(PaymentMethodConsts.BankTransfer, 4, 1_000m, "TR-001") });

    #endregion
}