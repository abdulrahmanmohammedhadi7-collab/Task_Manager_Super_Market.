using Application.Features.TransferOrders.Commands.CancelTransferOrder;
using FluentAssertions;

namespace Application.UnitTests.Features.TransferOrders.Commands.CancelTransferOrder;

public class CancelTransferOrderValidatorTests
{
    private readonly CancelTransferOrderValidator _validator = new();

    // يفحص نجاح التحقق عند إرسال رقم إذن تحويل صالح وسبب إلغاء ضمن الحد المسموح أو فارغ
    [Theory]
    [InlineData(10, "إلغاء بالخطأ")]
    [InlineData(10, null)]
    [InlineData(10, "")]
    public void Validate_WhenCommandIsValid_ShouldBeValid(int transferId, string? reason)
    {
        // Arrange
        var command = new CancelTransferOrderCommand(transferId, reason);

        // Act & Assert
        _validator.Validate(command).IsValid.Should().BeTrue();
    }

    // يفحص رفض الأمر إذا كان رقم إذن التحويل صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    public void Validate_WhenTransferIdIsInvalid_ShouldFailOnTransferId(int transferId)
    {
        // Arrange
        var command = new CancelTransferOrderCommand(transferId);

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CancelTransferOrderCommand.TransferId));
    }

    // يفحص قبول سبب الإلغاء عند 500 حرف بالضبط ورفضه عند تجاوز 500 حرف
    [Fact]
    public void Validate_WhenReasonExceeds500Chars_ShouldFailOnReason()
    {
        // Arrange
        var validBoundary = new CancelTransferOrderCommand(10, new string('س', 500));
        var invalidOver = new CancelTransferOrderCommand(10, new string('س', 501));

        // Act & Assert
        _validator.Validate(validBoundary).IsValid.Should().BeTrue();
        var result = _validator.Validate(invalidOver);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CancelTransferOrderCommand.Reason));
    }
}