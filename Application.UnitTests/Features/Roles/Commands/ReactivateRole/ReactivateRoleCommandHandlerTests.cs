using Application.Features.Roles.Commands.ReactivateRole;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Roles.Commands.ReactivateRole;

public class ReactivateRoleCommandHandlerTests
{
    private readonly Mock<IGenericRepository<Role>> _roleRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly ReactivateRoleCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 29, 10, 30, 0);

    public ReactivateRoleCommandHandlerTests()
    {
        _roleRepoMock = new Mock<IGenericRepository<Role>>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(1);

        _sut = new ReactivateRoleCommandHandler(_roleRepoMock.Object, _userMock.Object, _dateTimeMock.Object);
    }

    // يفحص الرفض برمز 401/404/409 عند مستخدم غير صالح أو دور غير موجود أو مفعّل بالفعل
    [Fact]
    public async Task Handle_WhenInvalidUserOrMissingOrAlreadyActive_ShouldReturnFailure()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new ReactivateRoleCommand(2), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(1);

        _roleRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync((Role?)null);
        (await _sut.Handle(new ReactivateRoleCommand(2), CancellationToken.None)).StatusCode.Should().Be(404);

        _roleRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(new Role { RoleId = 2, IsActive = true });
        (await _sut.Handle(new ReactivateRoleCommand(2), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص نجاح إعادة تفعيل دور معطّل وتصفير بيانات التعطيل وتحديث بيانات التدقيق والحفظ
    [Fact]
    public async Task Handle_WhenInactiveRole_ShouldReactivateResetFieldsAndSave()
    {
        var role = new Role { RoleId = 2, IsActive = false, DeactivatedByUserId = 1, DeactivatedDate = _fixedNow.AddDays(-3) };
        _roleRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(role);

        var result = await _sut.Handle(new ReactivateRoleCommand(2), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        role.IsActive.Should().BeTrue();
        role.DeactivatedByUserId.Should().BeNull();
        role.DeactivatedDate.Should().BeNull();
        role.LastModified.Should().Be(_fixedNow);
        role.UserModified.Should().Be(1);
        _roleRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}