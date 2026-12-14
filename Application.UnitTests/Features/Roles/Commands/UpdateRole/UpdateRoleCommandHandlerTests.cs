using Application.Features.Roles.Commands.UpdateRole;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Roles.Commands.UpdateRole;

public class UpdateRoleCommandHandlerTests
{
    private readonly FakeRoleRepository _roleRepo;
    private readonly FakeGenericRepository<Permission> _permissionRepo;
    private readonly FakeGenericRepository<RolePermission> _rolePermRepo;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly UpdateRoleCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 29, 9, 30, 0);

    public UpdateRoleCommandHandlerTests()
    {
        _roleRepo = new FakeRoleRepository();
        _permissionRepo = new FakeGenericRepository<Permission>(
            new Permission { PermissionId = 1, IsActive = true },
            new Permission { PermissionId = 2, IsActive = true },
            new Permission { PermissionId = 3, IsActive = true });
        _rolePermRepo = new FakeGenericRepository<RolePermission>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(1);

        _sut = new UpdateRoleCommandHandler(
            _roleRepo, _permissionRepo, _rolePermRepo, _userMock.Object, _dateTimeMock.Object, _unitOfWorkMock.Object);
    }

    // يفحص حماية الدور الأساسي (IsSystem) من تغيير اسمه برمز 400
    [Fact]
    public async Task Handle_WhenRenamingSystemRole_ShouldReturn400WithoutOpeningTransaction()
    {
        _roleRepo.SetData(new Role { RoleId = 1, RoleName = "Admin", IsSystem = true, IsActive = true });

        var result = await _sut.Handle(new UpdateRoleCommand(1, "SuperAdmin", new[] { 1 }), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("أساسي محمي");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص رفض التعديل إذا كان الدور معطلاً أو إحدى الصلاحيات غير صالحة
    [Fact]
    public async Task Handle_WhenRoleInactiveOrPermissionInvalid_ShouldReturn400()
    {
        _roleRepo.SetData(new Role { RoleId = 5, RoleName = "محاسب", IsActive = false });
        (await _sut.Handle(new UpdateRoleCommand(5, "محاسب", new[] { 1 }), CancellationToken.None)).StatusCode.Should().Be(400);

        _roleRepo.SetData(new Role { RoleId = 5, RoleName = "محاسب", IsActive = true });
        (await _sut.Handle(new UpdateRoleCommand(5, "محاسب", new[] { 1, 99 }), CancellationToken.None)).StatusCode.Should().Be(400);
    }

    // يفحص مزامنة الصلاحيات الثلاثية الكاملة: تعطيل صلاحية مُزالة (1)، إعادة تفعيل صلاحية معطلة (2)، وإضافة صلاحية جديدة (3)
    [Fact]
    public async Task Handle_WhenSyncingPermissions_ShouldDeactivateRemovedReactivateOldAndAddNewPermissions()
    {
        var role = new Role { RoleId = 5, RoleName = "قديم", IsSystem = false, IsActive = true };
        var perm1Active = new RolePermission { RoleId = 5, PermissionId = 1, IsActive = true };
        var perm2Inactive = new RolePermission { RoleId = 5, PermissionId = 2, IsActive = false, DeactivatedByUserId = 1, DeactivatedDate = _fixedNow.AddDays(-2) };

        _roleRepo.SetData(role);
        _rolePermRepo.SetData(perm1Active, perm2Inactive);

        // المطلوب الجديد: [2, 3] -> إزالة 1، إعادة تفعيل 2، وإضافة 3
        var result = await _sut.Handle(new UpdateRoleCommand(5, "  محاسب أول  ", new[] { 2, 3 }), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        role.RoleName.Should().Be("محاسب أول");
        role.LastModified.Should().Be(_fixedNow);

        perm1Active.IsActive.Should().BeFalse();
        perm1Active.DeactivatedByUserId.Should().Be(1);

        perm2Inactive.IsActive.Should().BeTrue();
        perm2Inactive.DeactivatedByUserId.Should().BeNull();

        _rolePermRepo.AddedItems.Should().ContainSingle();
        _rolePermRepo.AddedItems[0].PermissionId.Should().Be(3);

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private class FakeRoleRepository : FakeGenericRepository<Role>
    {
        public override Task<Role?> GetByIdAsync(int id) =>
            Task.FromResult(Store.FirstOrDefault(r => r.RoleId == id));
    }
}