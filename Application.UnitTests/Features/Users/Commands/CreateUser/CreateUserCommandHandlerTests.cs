using Application.Features.Users.Commands.CreateUser;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Users.Commands.CreateUser;

public class CreateUserCommandHandlerTests
{
    private readonly FakeGenericRepository<User> _userRepo;
    private readonly FakeGenericRepository<Role> _roleRepo;
    private readonly FakeGenericRepository<UserRole> _userRoleRepo;
    private readonly Mock<IPasswordHasher> _passwordHasherMock;
    private readonly Mock<ICurrentUserService> _currentUserMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly CreateUserCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 16, 0, 0);

    public CreateUserCommandHandlerTests()
    {
        _userRepo = new FakeGenericRepository<User>();
        _roleRepo = new FakeGenericRepository<Role>(
            new Role { RoleId = 1, IsActive = true },
            new Role { RoleId = 2, IsActive = true });
        _userRoleRepo = new FakeGenericRepository<UserRole>();
        _passwordHasherMock = new Mock<IPasswordHasher>();
        _currentUserMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _currentUserMock.Setup(u => u.UserId).Returns(1);
        _passwordHasherMock.Setup(h => h.HashPassword(It.IsAny<string>())).Returns("HASHED_PWD");
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _sut = new CreateUserCommandHandler(
            _userRepo, _roleRepo, _userRoleRepo, _passwordHasherMock.Object,
            _currentUserMock.Object, _dateTimeMock.Object, _unitOfWorkMock.Object);
    }

    // يفحص رفض الإنشاء برمز 401 للمستخدم غير الصالح، و400 إذا كان أحد الأدوار المختارة غير موجود أو معطلاً
    [Fact]
    public async Task Handle_WhenInvalidAdminOrInactiveRole_ShouldFailWithoutOpeningTransaction()
    {
        _currentUserMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new CreateUserCommand("cashier1", "Pass@123", new[] { 2 }), CancellationToken.None)).StatusCode.Should().Be(401);
        _currentUserMock.Setup(u => u.UserId).Returns(1);

        var badRoleRes = await _sut.Handle(new CreateUserCommand("cashier1", "Pass@123", new[] { 2, 99 }), CancellationToken.None);
        badRoleRes.StatusCode.Should().Be(400);
        badRoleRes.ErrorMessage.Should().Contain("الأدوار الوظيفية");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص المسار السعيد: تشفير كلمة المرور عبر IPasswordHasher وعدم حفظها نصاً صريحاً، ربط الأدوار بـ UserRole، واعتماد Commit برمز 201
    [Fact]
    public async Task Handle_WhenValidRequest_ShouldHashPasswordCreateUserAndRolesAndCommit201()
    {
        _userRepo.OnAdd = u => u.UserId = 44;

        var result = await _sut.Handle(new CreateUserCommand("  cashier1  ", "Secret123", new[] { 1, 2, 2 }), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(44);

        _userRepo.AddedItems.Should().ContainSingle();
        _userRepo.AddedItems[0].Username.Should().Be("cashier1");
        _userRepo.AddedItems[0].PasswordHash.Should().Be("HASHED_PWD");
        _userRepo.AddedItems[0].FailedLoginAttempts.Should().Be(0);

        _userRoleRepo.AddedItems.Should().HaveCount(2);
        _userRoleRepo.AddedItems.Select(ur => ur.RoleId).Should().BeEquivalentTo(new[] { 1, 2 });
        _userRoleRepo.AddedItems.Should().OnlyContain(ur => ur.UserId == 44 && ur.IsActive);

        _passwordHasherMock.Verify(h => h.HashPassword("Secret123"), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص عمل Rollback وإرجاع 500 عند حدوث استثناء أثناء الحفظ
    [Fact]
    public async Task Handle_WhenExceptionOccurs_ShouldRollbackAndReturn500()
    {
        _unitOfWorkMock.Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new Exception("SQL Error"));

        var result = await _sut.Handle(new CreateUserCommand("cashier1", "Secret123", new[] { 2 }), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(500);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }
}