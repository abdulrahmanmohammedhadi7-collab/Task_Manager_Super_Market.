using Application.Common.Models;
using FluentAssertions;

namespace Application.UnitTests.Interfaces.Models
{

    public class ResultTests
    {
        [Fact]
        public void Success_WithDefaultParameters_ShouldReturnSuccessWithStatus200()
        {
            // Arrange
            const int data = 42;

            // Act
            var result = Result<int>.Success(data);

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data.Should().Be(42);
            result.StatusCode.Should().Be(200);
            result.ErrorMessage.Should().BeNull();
            result.Message.Should().Be("تمت العملية بنجاح");
            result.WasAlreadyInRequestedState.Should().BeFalse();
        }

        [Fact]
        public void Success_WithCustomStatusCodeAndMessage_ShouldPreserveCustomValues()
        {
            // Arrange
            const string data = "INV-001";

            // Act
            var result = Result<string>.Success(data, statusCode: 201, message: "تم إنشاء الفاتورة");

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data.Should().Be("INV-001");
            result.StatusCode.Should().Be(201);
            result.Message.Should().Be("تم إنشاء الفاتورة");
            result.ErrorMessage.Should().BeNull();
        }

        [Theory]
        [InlineData(true, "السجل معطل مسبقاً")]
        [InlineData(false, "تم تعطيل السجل")]
        public void SuccessWithNote_ShouldSetWasAlreadyInRequestedStateCorrectly(bool wasAlreadyInState, string message)
        {
            // Act
            var result = Result<bool>.SuccessWithNote(true, wasAlreadyInState, message);

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data.Should().BeTrue();
            result.StatusCode.Should().Be(200);
            result.WasAlreadyInRequestedState.Should().Be(wasAlreadyInState);
            result.Message.Should().Be(message);
            result.ErrorMessage.Should().BeNull();
        }

        [Theory]
        [InlineData("خطأ في البيانات", 400)]
        [InlineData("غير موجود", 404)]
        [InlineData("غير مصرح", 403)]
        [InlineData("طلب مكرر", 409)]
        public void Failure_ShouldReturnFailureWithDefaultDataAndGivenStatusCode(string errorMessage, int statusCode)
        {
            // Act
            var result = Result<string>.Failure(errorMessage, statusCode);

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.Data.Should().BeNull();
            result.ErrorMessage.Should().Be(errorMessage);
            result.StatusCode.Should().Be(statusCode);
            result.Message.Should().BeNull();
            result.WasAlreadyInRequestedState.Should().BeFalse();
        }
    }
}
