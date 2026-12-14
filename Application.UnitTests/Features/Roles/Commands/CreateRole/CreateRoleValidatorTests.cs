using System.Linq.Expressions;
using Application.Features.Roles.Commands.CreateRole;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Roles.Commands.CreateRole;

public class CreateRoleValidatorTests
{
    private readonly Mock<IGenericRepository<Role>> _roleRepoMock;
    private readonly CreateRoleValidator _validator;

    public CreateRoleValidatorTests()
    {
        _roleRepoMock = new Mock<IGenericRepository<Role>>();
        _roleRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Role, bool>>>())).ReturnsAsync(false);
        _validator = new CreateRoleValidator(_roleRepoMock.Object);
    }

    // يفحص نجاح التحقق عند إرسال اسم دور وظيفي صالح وصلاحيات فريدة
    [Fact]
    public async Task ValidateAsync_WhenCommandIsValid_ShouldBeValid()
    {
        var cmd = new CreateRoleCommand("مشرف مبيعات", new[] { 1, 2 });
        (await _validator.ValidateAsync(cmd)).IsValid.Should().BeTrue();
    }

    // يفحص رفض الدور إذا كان الاسم غير صالح أو مكرراً أو الصلاحيات فارغة أو مكررة أو <= 0
    [Fact]
    public async Task ValidateAsync_WhenInvalidNamePermissionsOrDuplicate_ShouldFail()
    {
        (await _validator.ValidateAsync(new CreateRoleCommand("أب", new[] { 1 }))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateRoleCommand("مشرف  مبيعات", new[] { 1 }))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateRoleCommand("مشرف", Array.Empty<int>()))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateRoleCommand("مشرف", new[] { 1, 1 }))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateRoleCommand("مشرف", new[] { 1, 0 }))).IsValid.Should().BeFalse();

        _roleRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Role, bool>>>())).ReturnsAsync(true);
        (await _validator.ValidateAsync(new CreateRoleCommand("مشرف", new[] { 1 }))).IsValid.Should().BeFalse();
    }
}