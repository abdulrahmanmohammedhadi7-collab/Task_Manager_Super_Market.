using Application.Features.Orders.OrderReturns.Commands.CreateOrderReturn;
using FluentAssertions;
using FluentValidation.TestHelper;

namespace Application.UnitTests.Features.Orders.OrderReturns.Commands.CreateOrderReturn;

public class CreateOrderReturnValidatorTests
{
    private readonly CreateOrderReturnValidator _validator = new();

    // يفحص نجاح التحقق عند إرسال أمر مرتجع صالح بجميع الحقول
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

    // يفحص رفض الأمر إذا كان مفتاح منع التكرار IdempotencyKey فارغاً
    [Fact]
    public void Validate_WhenIdempotencyKeyIsEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = CreateValidCommand() with { IdempotencyKey = Guid.Empty };

        // Act & Assert
        _validator.TestValidate(command).ShouldHaveValidationErrorFor(x => x.IdempotencyKey);
    }

    // يفحص رفض الأمر إذا كان رقم الفاتورة الأصلية أو رقم الوردية صفراً أو سالباً
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    [InlineData(1, 0)]
    [InlineData(1, -2)]
    public void Validate_WhenOrderIdOrPeriodIdIsInvalid_ShouldHaveValidationError(int orderId, int periodId)
    {
        // Arrange
        var command = CreateValidCommand() with { OriginalOrderId = orderId, PeriodId = periodId };

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.IsValid.Should().BeFalse();
    }

    // يفحص رفض الأمر إذا تجاوز طول الملاحظات 1000 حرف
    [Fact]
    public void Validate_WhenNotesExceed1000Chars_ShouldHaveValidationError()
    {
        // Arrange
        var command = CreateValidCommand() with { Notes = new string('م', 1001) };

        // Act & Assert
        _validator.TestValidate(command).ShouldHaveValidationErrorFor(x => x.Notes);
    }

    // يفحص رفض الأمر إذا كانت قائمة الأصناف المرتجعة فارغة
    [Fact]
    public void Validate_WhenItemsIsEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = CreateValidCommand() with { Items = new List<OrderReturnItemCommand>() };

        // Act & Assert
        _validator.TestValidate(command).ShouldHaveValidationErrorFor(x => x.Items);
    }

    // يفحص منع تكرار نفس سطر الفاتورة (OrderDetailId) أكثر من مرة في نفس طلب المرتجع
    [Fact]
    public void Validate_WhenDuplicateOrderDetailIdExists_ShouldHaveValidationError()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Items = new List<OrderReturnItemCommand>
            {
                new(OrderDetailId: 10, QuantityReturned: 1m, DamagedQuantity: 0m, ReasonTypeId: 2),
                new(OrderDetailId: 10, QuantityReturned: 1m, DamagedQuantity: 1m, ReasonTypeId: 2)
            }
        };

        // Act & Assert
        _validator.TestValidate(command).ShouldHaveValidationErrorFor(x => x.Items);
    }

    // يفحص رفض السطر إذا كانت الكمية التالفة سالبة أو أكبر من إجمالي الكمية المرتجعة
    [Theory]
    [InlineData(2, -1)]   // تالف سالب
    [InlineData(2, 2.5)]  // تالف أكبر من الكمية المرتجعة
    public void Validate_WhenDamagedQuantityIsOutOfRange_ShouldHaveValidationError(decimal qtyReturned, decimal damagedQty)
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Items = new List<OrderReturnItemCommand>
            {
                new(OrderDetailId: 10, QuantityReturned: qtyReturned, DamagedQuantity: damagedQty, ReasonTypeId: 2)
            }
        };

        // Act & Assert
        _validator.TestValidate(command).ShouldHaveValidationErrorFor("Items[0].DamagedQuantity");
    }

    // يفحص السماح بأن تكون كامل الكمية المرتجعة تالفة (DamagedQuantity == QuantityReturned)
    [Fact]
    public void Validate_WhenAllReturnedQuantityIsDamaged_ShouldNotHaveValidationError()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Items = new List<OrderReturnItemCommand>
            {
                new(OrderDetailId: 10, QuantityReturned: 3m, DamagedQuantity: 3m, ReasonTypeId: 2)
            }
        };

        // Act & Assert
        _validator.TestValidate(command).ShouldNotHaveAnyValidationErrors();
    }

    // يفحص رفض السطر إذا كانت الكمية المرتجعة صفراً أو سالبة أو كان رقم السبب غير صالح
    [Theory]
    [InlineData(0, 0, 2)]
    [InlineData(-1, 0, 2)]
    [InlineData(1, 0, 0)]
    public void Validate_WhenItemQuantityOrReasonIsInvalid_ShouldFailValidation(decimal qty, decimal damaged, int reasonId)
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Items = new List<OrderReturnItemCommand>
            {
                new(OrderDetailId: 10, QuantityReturned: qty, DamagedQuantity: damaged, ReasonTypeId: reasonId)
            }
        };

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.IsValid.Should().BeFalse();
    }

    #region Helper

    private static CreateOrderReturnCommand CreateValidCommand() =>
        new(
            IdempotencyKey: Guid.NewGuid(),
            OriginalOrderId: 100,
            PeriodId: 5,
            Notes: "مرتجع تجريبي",
            Items: new List<OrderReturnItemCommand>
            {
                new(OrderDetailId: 10, QuantityReturned: 2m, DamagedQuantity: 0m, ReasonTypeId: 2)
            });

    #endregion
}