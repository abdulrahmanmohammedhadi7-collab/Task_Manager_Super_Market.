using Application.Features.Orders.Commands.CancelOrder;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation.TestHelper;
using Moq;

namespace Application.UnitTests.Features.Orders.Commands.CancelOrder;

public class CancelOrderValidatorTests
{
    private readonly Mock<IGenericRepository<Order>> _orderRepoMock;
    private readonly CancelOrderValidator _validator;

    public CancelOrderValidatorTests()
    {
        _orderRepoMock = new Mock<IGenericRepository<Order>>();

        _validator = new CancelOrderValidator(_orderRepoMock.Object);
    }
    // يفحص نجاح التحقق عند إرسال رقم فاتورة صالح وسبب إلغاء ضمن الحد المسموح
    [Fact]
    public void Validate_WhenCommandIsValid_ShouldNotHaveAnyValidationErrors()
    {
        // Arrange
        var command = new CancelOrderCommand(OrderId: 10, Reason: "خطأ في إدخال الصنف");

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    // يفحص نجاح التحقق عند إرسال سبب إلغاء فارغ أو بطول الحد الأقصى تماماً (500 حرف)
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Validate_WhenReasonIsNullOrEmpty_ShouldNotHaveValidationError(string? reason)
    {
        // Arrange
        var command = new CancelOrderCommand(OrderId: 10, Reason: reason);

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    // يفحص رفض الأمر إذا كان رقم الفاتورة صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Validate_WhenOrderIdIsZeroOrNegative_ShouldHaveValidationError(int orderId)
    {
        // Arrange
        var command = new CancelOrderCommand(OrderId: orderId, Reason: "سبب");

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.OrderId);
    }

    // يفحص رفض الأمر إذا تجاوز سبب الإلغاء 500 حرف وقبوله عند 500 حرف بالضبط
    [Fact]
    public void Validate_WhenReasonExceeds500Chars_ShouldHaveValidationError()
    {
        // Arrange
        var validAtBoundary = new CancelOrderCommand(OrderId: 10, Reason: new string('س', 500));
        var invalidOverBoundary = new CancelOrderCommand(OrderId: 10, Reason: new string('س', 501));

        // Act & Assert
        _validator.TestValidate(validAtBoundary).ShouldNotHaveAnyValidationErrors();
        _validator.TestValidate(invalidOverBoundary).ShouldHaveValidationErrorFor(x => x.Reason);
    }
}