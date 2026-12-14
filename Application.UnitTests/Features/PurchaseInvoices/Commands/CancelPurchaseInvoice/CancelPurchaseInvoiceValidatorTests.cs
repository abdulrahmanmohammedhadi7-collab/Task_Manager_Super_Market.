using Application.Features.PurchaseInvoices.Commands.CancelPurchaseInvoice;
using FluentAssertions;

namespace Application.UnitTests.Features.PurchaseInvoices.Commands.CancelPurchaseInvoice;

public class CancelPurchaseInvoiceValidatorTests
{
    private readonly CancelPurchaseInvoiceValidator _validator = new();

    // يفحص نجاح التحقق عند إرسال رقم فاتورة مشتريات صالح وسبب إلغاء ضمن الحد المسموح
    [Fact]
    public void Validate_WhenCommandIsValid_ShouldBeValid()
    {
        // Arrange
        var command = new CancelPurchaseInvoiceCommand(InvoiceId: 10, Reason: "خطأ في المورد");

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    // يفحص نجاح التحقق عند عدم إرسال سبب إلغاء (null أو نص فارغ)
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Validate_WhenReasonIsNullOrEmpty_ShouldBeValid(string? reason)
    {
        // Arrange
        var command = new CancelPurchaseInvoiceCommand(InvoiceId: 10, Reason: reason);

        // Act & Assert
        _validator.Validate(command).IsValid.Should().BeTrue();
    }

    // يفحص رفض الأمر إذا كان رقم فاتورة المشتريات صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Validate_WhenInvoiceIdIsInvalid_ShouldFailOnInvoiceId(int invoiceId)
    {
        // Arrange
        var command = new CancelPurchaseInvoiceCommand(InvoiceId: invoiceId);

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CancelPurchaseInvoiceCommand.InvoiceId));
    }

    // يفحص قبول سبب الإلغاء عند 500 حرف بالضبط ورفضه عند تجاوز 500 حرف
    [Fact]
    public void Validate_WhenReasonExceeds500Chars_ShouldFailOnReason()
    {
        // Arrange
        var validBoundary = new CancelPurchaseInvoiceCommand(10, new string('س', 500));
        var invalidOver = new CancelPurchaseInvoiceCommand(10, new string('س', 501));

        // Act & Assert
        _validator.Validate(validBoundary).IsValid.Should().BeTrue();
        var invalidResult = _validator.Validate(invalidOver);
        invalidResult.IsValid.Should().BeFalse();
        invalidResult.Errors.Should().Contain(e => e.PropertyName == nameof(CancelPurchaseInvoiceCommand.Reason));
    }
}