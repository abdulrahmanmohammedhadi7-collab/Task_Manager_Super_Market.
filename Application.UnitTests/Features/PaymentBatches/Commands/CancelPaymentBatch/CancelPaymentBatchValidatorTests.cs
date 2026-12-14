using Application.Features.PaymentBatches.Commands.CancelPaymentBatch;
using FluentAssertions;

namespace Application.UnitTests.Features.PaymentBatches.Commands.CancelPaymentBatch;

public class CancelPaymentBatchValidatorTests
{
    private readonly CancelPaymentBatchValidator _validator = new();

    // يفحص نجاح التحقق عند إرسال رقم سند صالح وسبب إلغاء ضمن الحد أو فارغ
    [Theory]
    [InlineData(10, "خطأ في المبلغ")]
    [InlineData(10, null)]
    [InlineData(10, "")]
    public void Validate_WhenCommandIsValid_ShouldBeValid(int batchId, string? reason)
    {
        _validator.Validate(new CancelPaymentBatchCommand(batchId, reason)).IsValid.Should().BeTrue();
    }

    // يفحص رفض الأمر إذا كان رقم السند صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Validate_WhenPaymentBatchIdIsInvalid_ShouldFail(int batchId)
    {
        var result = _validator.Validate(new CancelPaymentBatchCommand(batchId));
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CancelPaymentBatchCommand.PaymentBatchId));
    }

    // يفحص قبول سبب الإلغاء عند 500 حرف بالضبط ورفضه عند 501 حرف
    [Fact]
    public void Validate_WhenReasonExceeds500Chars_ShouldFailOnReason()
    {
        _validator.Validate(new CancelPaymentBatchCommand(10, new string('س', 500))).IsValid.Should().BeTrue();
        var invalid = _validator.Validate(new CancelPaymentBatchCommand(10, new string('س', 501)));
        invalid.IsValid.Should().BeFalse();
        invalid.Errors.Should().Contain(e => e.PropertyName == nameof(CancelPaymentBatchCommand.Reason));
    }
}