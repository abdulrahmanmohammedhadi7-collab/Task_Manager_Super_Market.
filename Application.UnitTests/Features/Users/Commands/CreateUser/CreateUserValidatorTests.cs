using System.Linq.Expressions;
using Application.Features.Users.Commands.CreateUser;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Users.Commands.CreateUser;

public class CreateUserValidatorTests
{
    private readonly Mock<IGenericRepository<User>> _userRepoMock;
    private readonly CreateUserValidator _validator;

    public CreateUserValidatorTests()
    {
        _userRepoMock = new Mock<IGenericRepository<User>>();
        _userRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<User, bool>>>())).ReturnsAsync(false);
        _validator = new CreateUserValidator(_userRepoMock.Object);
    }

    // يفحص نجاح التحقق عند إرسال بيانات مستخدم وكلمة مرور وأدوار صالحة
    [Fact]
    public async Task ValidateAsync_WhenCommandIsValid_ShouldBeValid()
    {
        var cmd = new CreateUserCommand("cashier1", "Pass@123", new[] { 2 });
        (await _validator.ValidateAsync(cmd)).IsValid.Should().BeTrue();
    }

    // يفحص رفض كلمة المرور القصيرة (< 6) أو التي تحتوي مسافات، ورفض تكرار أو فراغ الأدوار، أو تكرار اسم المستخدم في DB
    [Fact]
    public async Task ValidateAsync_WhenPasswordRolesOrDuplicateUsernameInvalid_ShouldFail()
    {
        (await _validator.ValidateAsync(new CreateUserCommand("ab", "Pass@123", new[] { 2 }))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateUserCommand("cashier1", "12345", new[] { 2 }))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateUserCommand("cashier1", "Pass 123", new[] { 2 }))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateUserCommand("cashier1", "Pass@123", Array.Empty<int>()))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateUserCommand("cashier1", "Pass@123", new[] { 2, 2 }))).IsValid.Should().BeFalse();

        _userRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<User, bool>>>())).ReturnsAsync(true);
        (await _validator.ValidateAsync(new CreateUserCommand("cashier1", "Pass@123", new[] { 2 }))).IsValid.Should().BeFalse();
    }
}