using Application.Interfaces.Models;
using FluentAssertions;

namespace Application.UnitTests.Interfaces.Models;

public class MoneyCalculatorTests
{
    [Theory]
    [InlineData(10.124, 10.12)]
    [InlineData(10.125, 10.13)] // MidpointRounding.AwayFromZero
    [InlineData(10.126, 10.13)]
    [InlineData(-10.125, -10.13)]
    [InlineData(0, 0)]
    [InlineData(100.5, 100.50)]
    public void RoundDecimal_ShouldRoundToTwoDecimalsAwayFromZero(decimal input, decimal expected)
    {
        // Act
        var result = MoneyCalculator.RoundDecimal(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-250.5)]
    public void RoundToNearestDenomination_WhenAmountIsZeroOrNegative_ShouldReturnZeros(decimal amount)
    {
        // Act
        var (roundedAmount, difference) = MoneyCalculator.RoundToNearestDenomination(amount);

        // Assert
        roundedAmount.Should().Be(0m);
        difference.Should().Be(0m);
    }

    [Theory]
    [InlineData(1, 100, 99)]       // حماية الفواتير الصغيرة من التحول إلى صفر
    [InlineData(20, 100, 80)]      // أقل من 50 -> يقرب لصفر ثم يُحمى بـ 100
    [InlineData(49.99, 100, 50.01)]
    public void RoundToNearestDenomination_WhenSmallAmountRoundsToZero_ShouldClampToSmallestUnit(
        decimal input, decimal expectedRounded, decimal expectedDiff)
    {
        // Act
        var (roundedAmount, difference) = MoneyCalculator.RoundToNearestDenomination(input);

        // Assert
        roundedAmount.Should().Be(expectedRounded);
        difference.Should().Be(expectedDiff);
        (input + difference).Should().Be(roundedAmount);
    }

    [Theory]
    [InlineData(50, 100, 50)]
    [InlineData(149.99, 100, -49.99)]
    [InlineData(150, 200, 50)]     // عند المنتصف تماماً -> يرتفع للأعلى
    [InlineData(200, 200, 0)]      // مضاعف دقيق للفئة
    [InlineData(1234.50, 1200, -34.50)]
    public void RoundToNearestDenomination_WhenValidPositiveAmount_ShouldRoundAndReturnExactDifference(
        decimal input, decimal expectedRounded, decimal expectedDiff)
    {
        // Act
        var (roundedAmount, difference) = MoneyCalculator.RoundToNearestDenomination(input);

        // Assert
        roundedAmount.Should().Be(expectedRounded);
        difference.Should().Be(expectedDiff);
        (input + difference).Should().Be(roundedAmount);
    }
}