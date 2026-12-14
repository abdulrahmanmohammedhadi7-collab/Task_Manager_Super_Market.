using Application.Features.Orders.OrderReturns.Commands.CancelOrderReturn;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation.TestHelper;
using Moq;

namespace Application.UnitTests.Features.Orders.OrderReturns.Commands.CancelOrderReturn;

public class CancelOrderReturnValidatorTests
{
    private readonly Mock<IGenericRepository<OrderReturn>> _orderReturnRepoMock;
    private readonly CancelOrderReturnValidator _validator;

    public CancelOrderReturnValidatorTests()
    {
        _orderReturnRepoMock = new Mock<IGenericRepository<OrderReturn>>();

        _validator = new CancelOrderReturnValidator(_orderReturnRepoMock.Object);
    }
    // يفحص نجاح التحقق عند إرسال رقم مرتجع صالح وسبب إلغاء ضمن الحد المسموح
    [Fact]
    public void Validate_WhenCommandIsValid_ShouldNotHaveAnyValidationErrors()
    {
        // Arrange
        var command = new CancelOrderReturnCommand(ReturnId: 10, Reason: "إلغاء بالخطأ");

        // Act & Assert
        _validator.TestValidate(command).ShouldNotHaveAnyValidationErrors();
    }

    // يفحص نجاح التحقق عند إرسال سبب إلغاء فارغ أو null
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Validate_WhenReasonIsNullOrEmpty_ShouldNotHaveValidationError(string? reason)
    {
        // Arrange
        var command = new CancelOrderReturnCommand(ReturnId: 10, Reason: reason);

        // Act & Assert
        _validator.TestValidate(command).ShouldNotHaveAnyValidationErrors();
    }

    // يفحص رفض الأمر إذا كان رقم المرتجع صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    public void Validate_WhenReturnIdIsZeroOrNegative_ShouldHaveValidationError(int returnId)
    {
        // Arrange
        var command = new CancelOrderReturnCommand(ReturnId: returnId);

        // Act & Assert
        _validator.TestValidate(command).ShouldHaveValidationErrorFor(x => x.ReturnId);
    }

    // يفحص قبول سبب الإلغاء عند 500 حرف بالضبط ورفضه عند تجاوز 500 حرف
    [Fact]
    public void Validate_WhenReasonExceeds500Chars_ShouldHaveValidationError()
    {
        // Arrange
        var validBoundary = new CancelOrderReturnCommand(ReturnId: 10, Reason: new string('س', 500));
        var invalidOver = new CancelOrderReturnCommand(ReturnId: 10, Reason: new string('س', 501));

        // Act & Assert
        _validator.TestValidate(validBoundary).ShouldNotHaveAnyValidationErrors();
        _validator.TestValidate(invalidOver).ShouldHaveValidationErrorFor(x => x.Reason);
    }
}