using Application.Features.Periods.Commands.OpenNewPeriod;
using FluentAssertions;

namespace Application.UnitTests.Features.Periods.Commands.OpenPeriod;

public class OpenPeriodValidatorTests
{
    private readonly OpenPeriodValidator _validator = new();

    // يفحص نجاح التحقق عند إرسال بيانات فتح وردية صالحة (بما فيها رصيد افتتاحي 0 وأطوال الاسم الحدية 3 و 50 حرفاً)
    [Theory]
    [InlineData(1, "صباح", 5000)]
    [InlineData(1, "ألف", 0)] // الحد الأدنى 3 أحرف ورصيد 0
    public void Validate_WhenCommandIsValid_ShouldBeValid(int registerId, string name, decimal openingCash)
    {
        // Arrange
        var command = new OpenPeriodCommand(registerId, name, openingCash);

        // Act & Assert
        _validator.Validate(command).IsValid.Should().BeTrue();
    }

    // يفحص رفض الأمر إذا كان رقم جهاز الكاشير صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_WhenRegisterIdIsInvalid_ShouldFailOnRegisterId(int registerId)
    {
        // Arrange
        var command = new OpenPeriodCommand(registerId, "وردية صباحية", 1_000m);

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(OpenPeriodCommand.RegisterId));
    }

    // يفحص رفض اسم الوردية إذا كان فارغاً أو أقل من 3 أحرف حقيقية أو يحتوي على مسافات مزدوجة أو يتجاوز 50 حرفاً
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("أب")]           // أقل من 3 أحرف
    [InlineData("  أب  ")]       // أقل من 3 أحرف بعد Trim
    [InlineData("وردية  صباحية")] // مسافتان متتاليتان
    public void Validate_WhenNameIsInvalid_ShouldFailOnName(string invalidName)
    {
        // Arrange
        var command = new OpenPeriodCommand(1, invalidName, 1_000m);

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(OpenPeriodCommand.Name));
    }

    // يفحص قبول الاسم عند 50 حرفاً بالضبط ورفضه عند 51 حرفاً
    [Fact]
    public void Validate_WhenNameLengthIsAtAndOver50Chars_ShouldValidateBoundaryCorrectly()
    {
        // Arrange
        var valid50 = new OpenPeriodCommand(1, new string('و', 50), 0m);
        var invalid51 = new OpenPeriodCommand(1, new string('و', 51), 0m);

        // Act & Assert
        _validator.Validate(valid50).IsValid.Should().BeTrue();
        var result = _validator.Validate(invalid51);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(OpenPeriodCommand.Name));
    }

    // يفحص رفض الأمر إذا كان الرصيد الافتتاحي سالباً
    [Fact]
    public void Validate_WhenOpeningCashIsNegative_ShouldFailOnOpeningCashYER()
    {
        // Arrange
        var command = new OpenPeriodCommand(1, "وردية صباحية", -1m);

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(OpenPeriodCommand.OpeningCashYER));
    }
}