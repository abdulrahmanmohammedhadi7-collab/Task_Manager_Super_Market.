using Application.Features.Periods.Commands.ClosePeriod;
using FluentAssertions;

namespace Application.UnitTests.Features.Periods.Commands.ClosePeriod;

public class ClosePeriodValidatorTests
{
    private readonly ClosePeriodValidator _validator = new();

    // يفحص نجاح التحقق عند إرسال بيانات إغلاق وردية صالحة (بما فيها مبلغ فعلي 0 وملاحظات فارغة)
    [Theory]
    [InlineData(5, 15000, "إغلاق مسائي")]
    [InlineData(5, 0, null)]
    public void Validate_WhenCommandIsValid_ShouldBeValid(int periodId, decimal actualCash, string? notes)
    {
        // Arrange
        var command = new ClosePeriodCommand(PeriodId: periodId, ActualCashYER: actualCash, ClosingNotes: notes);

        // Act & Assert
        _validator.Validate(command).IsValid.Should().BeTrue();
    }

    // يفحص رفض الأمر إذا كان رقم الوردية صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void Validate_WhenPeriodIdIsInvalid_ShouldFailOnPeriodId(int periodId)
    {
        // Arrange
        var command = new ClosePeriodCommand(PeriodId: periodId, ActualCashYER: 1000m, ClosingNotes: null);

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(ClosePeriodCommand.PeriodId));
    }

    // يفحص رفض الأمر إذا كان المبلغ الفعلي المعدود في الدرج سالباً
    [Fact]
    public void Validate_WhenActualCashIsNegative_ShouldFailOnActualCashYER()
    {
        // Arrange
        var command = new ClosePeriodCommand(PeriodId: 5, ActualCashYER: -50m, ClosingNotes: null);

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(ClosePeriodCommand.ActualCashYER));
    }

    // يفحص قبول ملاحظات الإغلاق عند 1000 حرف بالضبط ورفضها عند تجاوز 1000 حرف
    [Fact]
    public void Validate_WhenClosingNotesExceed1000Chars_ShouldFailOnClosingNotes()
    {
        // Arrange
        var validBoundary = new ClosePeriodCommand(PeriodId: 5, ActualCashYER: 0m, ClosingNotes: new string('م', 1000));
        var invalidOver = new ClosePeriodCommand(PeriodId: 5, ActualCashYER: 0m, ClosingNotes: new string('م', 1001));

        // Act & Assert
        _validator.Validate(validBoundary).IsValid.Should().BeTrue();
        var invalidResult = _validator.Validate(invalidOver);
        invalidResult.IsValid.Should().BeFalse();
        invalidResult.Errors.Should().Contain(e => e.PropertyName == nameof(ClosePeriodCommand.ClosingNotes));
    }
}