using System.Linq.Expressions;
using Application.Features.Roles.Commands.DeactivateRole;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Roles.Commands.DeactivateRole;

public class DeactivateRoleCommandHandlerTests
{
    private readonly Mock<IGenericRepository<Role>> _roleRepoMock;
    private readonly Mock<IGenericRepository<UserRole>> _userRoleRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly DeactivateRoleCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 29, 10, 0, 0);

    public DeactivateRoleCommandHandlerTests()
    {
        _roleRepoMock = new Mock<IGenericRepository<Role>>();
        _userRoleRepoMock = new Mock<IGenericRepository<UserRole>>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(1);
        _userRoleRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<UserRole, bool>>>())).ReturnsAsync(false);

        _sut = new DeactivateRoleCommandHandler(
            _roleRepoMock.Object, _userRoleRepoMock.Object, _userMock.Object, _dateTimeMock.Object);
    }

    // يفحص الرفض برمز 401/404/409 عند مستخدم غير صالح أو دور غير موجود أو معطّل مسبقاً
    [Fact]
    public async Task Handle_WhenInvalidUserOrMissingOrAlreadyInactive_ShouldReturnFailure()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new DeactivateRoleCommand(2), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(1);

        _roleRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync((Role?)null);
        (await _sut.Handle(new DeactivateRoleCommand(2), CancellationToken.None)).StatusCode.Should().Be(404);

        _roleRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(new Role { RoleId = 2, IsActive = false });
        (await _sut.Handle(new DeactivateRoleCommand(2), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص منع تعطيل دور أساسي محمي (IsSystem = true) برمز 400، ومنع تعطيل دور مرتبط بمستخدمين فعالين برمز 409
    [Fact]
    public async Task Handle_WhenSystemRoleOrHasActiveUsers_ShouldFailWithoutSaving()
    {
        _roleRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new Role { RoleId = 1, IsSystem = true, IsActive = true });
        (await _sut.Handle(new DeactivateRoleCommand(1), CancellationToken.None)).StatusCode.Should().Be(400);

        _roleRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(new Role { RoleId = 2, IsSystem = false, IsActive = true });
        _userRoleRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<UserRole, bool>>>())).ReturnsAsync(true);
        (await _sut.Handle(new DeactivateRoleCommand(2), CancellationToken.None)).StatusCode.Should().Be(409);

        _roleRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح تعطيل دور غير نظامي وخالٍ من المستخدمين الفعالين وتحديث بيانات التدقيق والحفظ
    [Fact]
    public async Task Handle_WhenValidCustomRoleWithoutActiveUsers_ShouldDeactivateAndSave()
    {
        var role = new Role { RoleId = 2, IsSystem = false, IsActive = true };
        _roleRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(role);

        var result = await _sut.Handle(new DeactivateRoleCommand(2), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        role.IsActive.Should().BeFalse();
        role.DeactivatedByUserId.Should().Be(1);
        role.DeactivatedDate.Should().Be(_fixedNow);
        _roleRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}