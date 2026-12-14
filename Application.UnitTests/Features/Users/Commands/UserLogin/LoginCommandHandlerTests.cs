using Application.Features.Users.Commands.UserLogin;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Users.Commands.UserLogin;

public class LoginCommandHandlerTests
{
    private readonly FakeGenericRepository<User> _userRepo;
    private readonly FakeGenericRepository<UserRole> _userRoleRepo;
    private readonly Mock<IRolePermissionRepository> _rolePermissionRepoMock;
    private readonly Mock<IPasswordHasher> _passwordHasherMock;
    private readonly Mock<IJwtProvider> _jwtProviderMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;

    private readonly LoginCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 18, 0, 0);

    public LoginCommandHandlerTests()
    {
        _userRepo = new FakeGenericRepository<User>();
        _userRoleRepo = new FakeGenericRepository<UserRole>();
        _rolePermissionRepoMock = new Mock<IRolePermissionRepository>();
        _passwordHasherMock = new Mock<IPasswordHasher>();
        _jwtProviderMock = new Mock<IJwtProvider>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _passwordHasherMock.Setup(h => h.VerifyPassword(It.IsAny<string>(), It.IsAny<string>())).Returns(true);
        _rolePermissionRepoMock.Setup(r => r.GetPermissionCodesForUserAsync(It.IsAny<int>()))
            .ReturnsAsync(new List<string> { "CREATE_ORDER", "create_order", "VIEW_REPORTS" });
        _jwtProviderMock.Setup(j => j.GenerateToken(It.IsAny<User>(), It.IsAny<List<string>>())).Returns("JWT_TOKEN_123");

        _sut = new LoginCommandHandler(
            _userRepo, _userRoleRepo, _rolePermissionRepoMock.Object,
            _passwordHasherMock.Object, _jwtProviderMock.Object, _dateTimeMock.Object);
    }

    // يفحص إرجاع 401 إذا لم يوجد المستخدم، و403 إذا كان الحساب موقوفاً مسبقاً دون توليد توكن
    [Fact]
    public async Task Handle_WhenUserNotFoundOrInactive_ShouldReturn401Or403()
    {
        (await _sut.Handle(new LoginCommand("unknown", "123456"), CancellationToken.None)).StatusCode.Should().Be(401);

        _userRepo.SetData(new User { UserId = 1, Username = "admin", IsActive = false });
        var inactiveRes = await _sut.Handle(new LoginCommand("admin", "123456"), CancellationToken.None);
        inactiveRes.StatusCode.Should().Be(403);
        inactiveRes.ErrorMessage.Should().Contain("موقوف");
    }

    // يفحص زيادة عداد المحاولات الخاطئة بـ 1 وإرجاع 401 عند كلمة مرور خاطئة (أقل من 5 محاولات) مع بقاء الحساب نشطاً
    [Fact]
    public async Task Handle_WhenWrongPasswordBelowLockoutThreshold_ShouldIncrementAttemptsAndReturn401()
    {
        var user = new User { UserId = 1, Username = "cashier", PasswordHash = "H", IsActive = true, FailedLoginAttempts = 2 };
        _userRepo.SetData(user);
        _passwordHasherMock.Setup(h => h.VerifyPassword("wrong", "H")).Returns(false);

        var result = await _sut.Handle(new LoginCommand("cashier", "wrong"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
        user.FailedLoginAttempts.Should().Be(3);
        user.IsActive.Should().BeTrue();
        _userRepo.SaveChangesCallCount.Should().Be(1);
    }

    // يفحص حظر الحساب تلقائياً برمز 403 عند المحاولة الخاطئة الخامسة (FailedLoginAttempts == 5) وتعبئة حقول التعطيل المنطقي
    [Fact]
    public async Task Handle_WhenFifthFailedPasswordAttempt_ShouldLockoutAccountAndReturn403()
    {
        var user = new User { UserId = 1, Username = "cashier", PasswordHash = "H", IsActive = true, FailedLoginAttempts = 4 };
        _userRepo.SetData(user);
        _passwordHasherMock.Setup(h => h.VerifyPassword("wrong", "H")).Returns(false);

        var result = await _sut.Handle(new LoginCommand("cashier", "wrong"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(403);
        result.ErrorMessage.Should().Contain("حظر الحساب");

        user.FailedLoginAttempts.Should().Be(5);
        user.IsActive.Should().BeFalse();
        user.DeactivatedByUserId.Should().Be(1);
        user.DeactivatedDate.Should().Be(_fixedNow);
        _userRepo.SaveChangesCallCount.Should().Be(1);
        _jwtProviderMock.Verify(j => j.GenerateToken(It.IsAny<User>(), It.IsAny<List<string>>()), Times.Never);
    }

    // يفحص رفض الدخول برمز 403 إذا لم يكن للمستخدم أي دور وظيفي فعّال حالياً
    [Fact]
    public async Task Handle_WhenUserHasNoActiveRoles_ShouldReturn403WithoutGeneratingToken()
    {
        var user = new User { UserId = 1, Username = "cashier", PasswordHash = "H", IsActive = true };
        _userRepo.SetData(user);
        _userRoleRepo.SetData(new UserRole { UserId = 1, IsActive = true, Role = new Role { RoleName = "Cashier", IsActive = false } }); // دور معطّل

        var result = await _sut.Handle(new LoginCommand("cashier", "Pass@123"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(403);
        result.ErrorMessage.Should().Contain("دور وظيفي مفعل");
        _jwtProviderMock.Verify(j => j.GenerateToken(It.IsAny<User>(), It.IsAny<List<string>>()), Times.Never);
    }

    // يفحص المسار السعيد: تصفير عداد المحاولات، تحديث LastLoginDate، إزالة تكرار الصلاحيات دون حساسية للأحرف، وتوليد JWT
    [Fact]
    public async Task Handle_WhenValidCredentialsWithActiveRole_ShouldResetAttemptsDeduplicatePermissionsAndReturnToken()
    {
        var user = new User { UserId = 1, Username = "admin", PasswordHash = "H", IsActive = true, FailedLoginAttempts = 3 };
        _userRepo.SetData(user);
        _userRoleRepo.SetData(new UserRole { UserId = 1, IsActive = true, Role = new Role { RoleName = "Admin", IsActive = true } });

        var result = await _sut.Handle(new LoginCommand("  admin  ", "Pass@123"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        result.Data!.Token.Should().Be("JWT_TOKEN_123");
        result.Data.Username.Should().Be("admin");
        result.Data.Roles.Should().ContainSingle().Which.Should().Be("Admin");
        result.Data.Permissions.Should().HaveCount(2); // أُزيل تكرار CREATE_ORDER / create_order

        user.FailedLoginAttempts.Should().Be(0);
        user.LastLoginDate.Should().Be(_fixedNow);
        _userRepo.SaveChangesCallCount.Should().Be(1);
    }
}