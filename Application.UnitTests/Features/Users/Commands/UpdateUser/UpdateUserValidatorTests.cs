using System.Linq.Expressions;
using Application.Features.Users.Commands.UpdateUser;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Users.Commands.UpdateUser;

public class UpdateUserValidatorTests
{
    private readonly Mock<IGenericRepository<User>> _userRepoMock;
    private readonly UpdateUserValidator _validator;

    public UpdateUserValidatorTests()
    {
        _userRepoMock = new Mock<IGenericRepository<User>>();
        _userRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<User, bool>>>())).ReturnsAsync(false);
        _validator = new UpdateUserValidator(_userRepoMock.Object);
    }

    // يفحص نجاح التحقق عند تعديل مستخدم ببيانات صالحة مع السماح ببقاء نفس اسمه لنفس المستخدم
    [Fact]
    public async Task ValidateAsync_WhenSameUserKeepsOwnUsername_ShouldBeValid()
    {
        var self = new User { UserId = 10, Username = "cashier1" };
        _userRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<User, bool>>>()))
            .ReturnsAsync((Expression<Func<User, bool>> pred) => pred.Compile()(self));

        var cmd = new UpdateUserCommand(UserId: 10, Username: "cashier1", RoleIds: new[] { 2 });
        (await _validator.ValidateAsync(cmd)).IsValid.Should().BeTrue();
    }

    // يفحص رفض التعديل عند اسم مكرر لمستخدم آخر أو أدوار فارغة/مكررة
    [Fact]
    public async Task ValidateAsync_WhenDuplicateUsernameOrInvalidRoles_ShouldFail()
    {
        (await _validator.ValidateAsync(new UpdateUserCommand(UserId: 10, Username: "cashier1", RoleIds: Array.Empty<int>()))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new UpdateUserCommand(UserId: 10, Username: "cashier1", RoleIds: new[] { 2, 2 }))).IsValid.Should().BeFalse();

        var other = new User { UserId = 99, Username = "cashier1" };
        _userRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<User, bool>>>()))
            .ReturnsAsync((Expression<Func<User, bool>> pred) => pred.Compile()(other));
        (await _validator.ValidateAsync(new UpdateUserCommand(UserId: 10, Username: "cashier1", RoleIds: new[] { 2 }))).IsValid.Should().BeFalse();
    }
}