using Application.Features.TransferOrders.Commands.CreateTransferOrder;
using FluentAssertions;

namespace Application.UnitTests.Features.TransferOrders.Commands.CreateTransferOrder;

public class CreateTransferOrderValidatorTests
{
    private readonly CreateTransferOrderValidator _validator = new();

    // يفحص نجاح التحقق عند إرسال أمر تحويل مخزني صالح بين موقعين مختلفين
    [Fact]
    public void Validate_WhenCommandIsValid_ShouldBeValid()
    {
        // Arrange
        var command = CreateValidCommand();

        // Act & Assert
        _validator.Validate(command).IsValid.Should().BeTrue();
    }

    // يفحص رفض الأمر إذا كان مفتاح منع التكرار IdempotencyKey فارغاً
    [Fact]
    public void Validate_WhenIdempotencyKeyIsEmpty_ShouldFailOnIdempotencyKey()
    {
        // Arrange
        var command = CreateValidCommand() with { IdempotencyKey = Guid.Empty };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateTransferOrderCommand.IdempotencyKey));
    }

    // يفحص رفض الأمر إذا كان الموقع المرسل أو المستلم غير صالح أو متطابقين (تحويل لنفس الموقع)
    [Theory]
    [InlineData(0, 2)]  // موقع مرسل غير صالح
    [InlineData(1, 0)]  // موقع مستلم غير صالح
    [InlineData(1, 1)]  // نفس الموقع
    public void Validate_WhenLocationsAreInvalidOrSame_ShouldFail(int fromLoc, int toLoc)
    {
        // Arrange
        var command = CreateValidCommand() with { FromLocationId = fromLoc, ToLocationId = toLoc };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
    }

    // يفحص رفض الأمر إذا تجاوز طول الملاحظات 1000 حرف
    [Fact]
    public void Validate_WhenNotesExceed1000Chars_ShouldFailOnNotes()
    {
        // Arrange
        var command = CreateValidCommand() with { Notes = new string('م', 1001) };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateTransferOrderCommand.Notes));
    }

    // يفحص رفض الأمر إذا كانت قائمة الأصناف فارغة أو بها تكرار لنفس رقم الوحدة (UnitId)
    [Fact]
    public void Validate_WhenItemsIsEmptyOrHasDuplicateUnitId_ShouldFailOnItems()
    {
        // Arrange
        var emptyCmd = CreateValidCommand() with { Items = Array.Empty<CreateTransferOrderItemCommand>() };
        var duplicateCmd = CreateValidCommand() with
        {
            Items = new[]
            {
                new CreateTransferOrderItemCommand(1, 2m),
                new CreateTransferOrderItemCommand(1, 3m)
            }
        };

        // Act & Assert
        _validator.Validate(emptyCmd).IsValid.Should().BeFalse();
        var dupResult = _validator.Validate(duplicateCmd);
        dupResult.IsValid.Should().BeFalse();
        dupResult.Errors.Should().Contain(e => e.PropertyName == nameof(CreateTransferOrderCommand.Items));
    }

    // يفحص رفض الصنف إذا كان رقم الوحدة أو الكمية المحولة صفراً أو سالباً
    [Theory]
    [InlineData(0, 5)]
    [InlineData(-1, 5)]
    [InlineData(1, 0)]
    [InlineData(1, -2)]
    public void Validate_WhenItemFieldsAreInvalid_ShouldFail(int unitId, decimal qty)
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Items = new[] { new CreateTransferOrderItemCommand(unitId, qty) }
        };

        // Act & Assert
        _validator.Validate(command).IsValid.Should().BeFalse();
    }

    #region Helper

    private static CreateTransferOrderCommand CreateValidCommand() =>
        new(
            IdempotencyKey: Guid.NewGuid(),
            FromLocationId: 1,
            ToLocationId: 2,
            Notes: "تحويل للمعرض",
            Items: new[] { new CreateTransferOrderItemCommand(UnitId: 1, Quantity: 5m) });

    #endregion
}