using Application.Features.Users.Commands.ResetPassword;
using FluentAssertions;

namespace Application.UnitTests.Features.Users.Commands.ResetPassword;

public class ResetPasswordValidatorTests
{
    private readonly ResetPasswordValidator _validator = new();

    // يفحص نجاح التحقق عند إرسال معرف مستخدم صالح وكلمة مرور جديدة من 6 خانات فأكثر
    [Fact]
    public void Validate_WhenCommandIsValid_ShouldBeValid()
    {
        _validator.Validate(new ResetPasswordCommand(10, "NewPass@1")).IsValid.Should().BeTrue();
    }

    // يفحص رفض إعادة التعيين عند معرف مستخدم <= 0 أو كلمة مرور فارغة أو أقل من 6 خانات
    [Theory]
    [InlineData(0, "NewPass@1")]
    [InlineData(10, "")]
    [InlineData(10, "12345")]
    public void Validate_WhenUserIdOrPasswordInvalid_ShouldFail(int userId, string password)
    {
        _validator.Validate(new ResetPasswordCommand(userId, password)).IsValid.Should().BeFalse();
    }
}