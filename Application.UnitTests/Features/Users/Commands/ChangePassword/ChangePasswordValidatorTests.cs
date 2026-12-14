using Application.Features.Users.Commands.ChangePassword;
using FluentAssertions;

namespace Application.UnitTests.Features.Users.Commands.ChangePassword;

public class ChangePasswordValidatorTests
{
    private readonly ChangePasswordValidator _validator = new();

    // يفحص نجاح التحقق عند إدخال كلمة مرور حالية وجديدة مختلفة ومطابقة للتأكيد
    [Fact]
    public void Validate_WhenCommandIsValid_ShouldBeValid()
    {
        _validator.Validate(new ChangePasswordCommand("OldPass1", "NewPass2", "NewPass2")).IsValid.Should().BeTrue();
    }

    // يفحص رفض كلمة المرور الجديدة إذا كانت قصيرة (< 6) أو مطابقة للقديمة أو غير مطابقة للتأكيد
    [Theory]
    [InlineData("OldPass1", "12345", "12345")]        // أقل من 6 أحرف
    [InlineData("OldPass1", "OldPass1", "OldPass1")]  // مطابقة للقديمة
    [InlineData("OldPass1", "NewPass2", "Mismatch")]  // التأكيد غير مطابق
    public void Validate_WhenPasswordRulesViolated_ShouldFail(string current, string next, string confirm)
    {
        _validator.Validate(new ChangePasswordCommand(current, next, confirm)).IsValid.Should().BeFalse();
    }
}