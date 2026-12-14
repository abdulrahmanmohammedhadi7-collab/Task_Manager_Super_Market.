using Application.Features.Users.Commands.UpdateUser;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Users.Commands.UpdateUser;

public class UpdateUserCommandHandlerTests
{
    private readonly FakeUserRepository _userRepo;
    private readonly FakeGenericRepository<Role> _roleRepo;
    private readonly FakeGenericRepository<UserRole> _userRoleRepo;
    private readonly Mock<ICurrentUserService> _currentUserMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly UpdateUserCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 16, 30, 0);

    public UpdateUserCommandHandlerTests()
    {
        _userRepo = new FakeUserRepository();
        _roleRepo = new FakeGenericRepository<Role>(
            new Role { RoleId = 1, IsSystem = true, IsActive = true },   // Admin
            new Role { RoleId = 2, IsSystem = false, IsActive = true },  // Cashier
            new Role { RoleId = 3, IsSystem = false, IsActive = true },  // Accountant
            new Role { RoleId = 4, IsSystem = false, IsActive = true }); // StoreKeeper
        _userRoleRepo = new FakeGenericRepository<UserRole>();
        _currentUserMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _currentUserMock.Setup(u => u.UserId).Returns(1);

        _sut = new UpdateUserCommandHandler(
            _userRepo, _roleRepo, _userRoleRepo,
            _currentUserMock.Object, _dateTimeMock.Object, _unitOfWorkMock.Object);
    }

    // يفحص منع المدير من سحب الدور الإداري الأساسي (IsSystem) من حسابه الشخصي برمز 400
    [Fact]
    public async Task Handle_WhenAdminTriesToRemoveSystemRoleFromSelf_ShouldReturn400WithoutOpeningTransaction()
    {
        var admin = new User { UserId = 1, Username = "admin", IsActive = true };
        _userRepo.SetData(admin);
        _userRoleRepo.SetData(new UserRole { UserId = 1, RoleId = 1, IsActive = true, User = admin });

        var result = await _sut.Handle(new UpdateUserCommand(UserId: 1, Username: "admin", RoleIds: new[] { 2 }), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("حسابك الشخصي");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص منع سحب الدور الإداري الأساسي برمز 409 من آخر مدير فعال في النظام
    [Fact]
    public async Task Handle_WhenRemovingSystemRoleFromLastActiveAdmin_ShouldReturn409WithoutOpeningTransaction()
    {
        _currentUserMock.Setup(u => u.UserId).Returns(99); // مستخدم آخر يحاول تعديل المدير الوحيد (1)
        var onlyAdmin = new User { UserId = 1, Username = "admin", IsActive = true };
        _userRepo.SetData(onlyAdmin);
        _userRoleRepo.SetData(new UserRole { UserId = 1, RoleId = 1, IsActive = true, User = onlyAdmin });

        var result = await _sut.Handle(new UpdateUserCommand(UserId: 1, Username: "admin", RoleIds: new[] { 2 }), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("آخر مدير فعال");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص مزامنة الأدوار الثلاثية الكاملة في معاملة واحدة: تعطيل دور أُزيل (2)، إعادة تفعيل دور كان معطلاً (3)، وإضافة دور جديد كلياً (4)
    [Fact]
    public async Task Handle_WhenSyncingRoles_ShouldDeactivateRemovedReactivateOldAndAddNewRolesInSingleTransaction()
    {
        var user = new User { UserId = 10, Username = "old_name", IsActive = true };
        var role2Active = new UserRole { UserId = 10, RoleId = 2, IsActive = true, User = user };
        var role3Inactive = new UserRole { UserId = 10, RoleId = 3, IsActive = false, DeactivatedByUserId = 1, DeactivatedDate = _fixedNow.AddDays(-5), User = user };

        _userRepo.SetData(user);
        _userRoleRepo.SetData(role2Active, role3Inactive);

        // المطلوب الجديد: [3, 4] -> إزالة 2، إعادة تفعيل 3، وإضافة 4 جديد
        var result = await _sut.Handle(new UpdateUserCommand(UserId: 10, Username: "  new_name  ", RoleIds: new[] { 3, 4 }), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        user.Username.Should().Be("new_name");
        user.LastModified.Should().Be(_fixedNow);

        role2Active.IsActive.Should().BeFalse();
        role2Active.DeactivatedByUserId.Should().Be(1);
        role2Active.DeactivatedDate.Should().Be(_fixedNow);

        role3Inactive.IsActive.Should().BeTrue();
        role3Inactive.DeactivatedByUserId.Should().BeNull();
        role3Inactive.DeactivatedDate.Should().BeNull();

        _userRoleRepo.AddedItems.Should().ContainSingle();
        _userRoleRepo.AddedItems[0].RoleId.Should().Be(4);
        _userRoleRepo.AddedItems[0].UserId.Should().Be(10);

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private class FakeUserRepository : FakeGenericRepository<User>
    {
        public override Task<User?> GetByIdAsync(int id) =>
            Task.FromResult(Store.FirstOrDefault(u => u.UserId == id));
    }
}