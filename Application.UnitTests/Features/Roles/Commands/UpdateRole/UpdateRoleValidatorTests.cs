using System.Linq.Expressions;
using Application.Features.Roles.Commands.UpdateRole;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Roles.Commands.UpdateRole;

public class UpdateRoleValidatorTests
{
    private readonly Mock<IGenericRepository<Role>> _roleRepoMock;
    private readonly UpdateRoleValidator _validator;

    public UpdateRoleValidatorTests()
    {
        _roleRepoMock = new Mock<IGenericRepository<Role>>();
        _roleRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Role, bool>>>())).ReturnsAsync(false);
        _validator = new UpdateRoleValidator(_roleRepoMock.Object);
    }

    // يفحص قبول تعديل دور وظيفي صالح مع السماح ببقاء نفس اسمه لنفس الدور
    [Fact]
    public async Task ValidateAsync_WhenSameRoleKeepsOwnName_ShouldBeValid()
    {
        var self = new Role { RoleId = 5, RoleName = "محاسب" };
        _roleRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Role, bool>>>()))
            .ReturnsAsync((Expression<Func<Role, bool>> pred) => pred.Compile()(self));

        (await _validator.ValidateAsync(new UpdateRoleCommand(5, "محاسب", new[] { 1 }))).IsValid.Should().BeTrue();
    }

    // يفحص رفض التعديل عند اسم مكرر لدور آخر أو معرف <= 0 أو صلاحيات فارغة/مكررة
    [Fact]
    public async Task ValidateAsync_WhenDuplicateNameOrInvalidFields_ShouldFail()
    {
        (await _validator.ValidateAsync(new UpdateRoleCommand(0, "محاسب", new[] { 1 }))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new UpdateRoleCommand(5, "محاسب", Array.Empty<int>()))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new UpdateRoleCommand(5, "محاسب", new[] { 1, 1 }))).IsValid.Should().BeFalse();

        var other = new Role { RoleId = 99, RoleName = "محاسب" };
        _roleRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Role, bool>>>()))
            .ReturnsAsync((Expression<Func<Role, bool>> pred) => pred.Compile()(other));
        (await _validator.ValidateAsync(new UpdateRoleCommand(5, "محاسب", new[] { 1 }))).IsValid.Should().BeFalse();
    }
}