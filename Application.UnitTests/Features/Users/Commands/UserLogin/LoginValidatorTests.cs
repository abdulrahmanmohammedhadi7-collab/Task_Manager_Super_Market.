using Application.Features.Users.Commands.Login;
using Application.Features.Users.Commands.UserLogin;
using FluentAssertions;

namespace Application.UnitTests.Features.Users.Commands.UserLogin;

public class LoginValidatorTests
{
    private readonly LoginValidator _validator = new();

    // يفحص نجاح التحقق عند إدخال اسم المستخدم وكلمة المرور
    [Fact]
    public void Validate_WhenUsernameAndPasswordProvided_ShouldBeValid()
    {
        _validator.Validate(new LoginCommand("admin", "Pass@123")).IsValid.Should().BeTrue();
    }

    // يفحص رفض تسجيل الدخول عند فراغ اسم المستخدم أو كلمة المرور
    [Theory]
    [InlineData("", "Pass@123")]
    [InlineData("admin", "")]
    public void Validate_WhenUsernameOrPasswordEmpty_ShouldFail(string username, string password)
    {
        _validator.Validate(new LoginCommand(username, password)).IsValid.Should().BeFalse();
    }
}