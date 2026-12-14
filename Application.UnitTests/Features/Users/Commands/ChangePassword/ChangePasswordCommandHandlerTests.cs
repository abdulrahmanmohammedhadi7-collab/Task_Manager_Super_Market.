using Application.Features.Users.Commands.ChangePassword;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Users.Commands.ChangePassword;

public class ChangePasswordCommandHandlerTests
{
    private readonly Mock<IGenericRepository<User>> _userRepoMock;
    private readonly Mock<IPasswordHasher> _passwordHasherMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly ChangePasswordCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 18, 30, 0);

    public ChangePasswordCommandHandlerTests()
    {
        _userRepoMock = new Mock<IGenericRepository<User>>();
        _passwordHasherMock = new Mock<IPasswordHasher>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _passwordHasherMock.Setup(h => h.HashPassword("NewPass2")).Returns("NEW_HASH");

        _sut = new ChangePasswordCommandHandler(
            _userRepoMock.Object, _passwordHasherMock.Object, _userMock.Object, _dateTimeMock.Object);
    }

    // يفحص الرفض برمز 401/404/400 عند مستخدم غير صالح أو حساب موقوف أو كلمة مرور حالية خاطئة
    [Fact]
    public async Task Handle_WhenInvalidUserOrInactiveOrWrongCurrentPassword_ShouldFailWithoutSaving()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new ChangePasswordCommand("Old", "NewPass2", "NewPass2"), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(7);

        _userRepoMock.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(new User { UserId = 7, IsActive = false });
        (await _sut.Handle(new ChangePasswordCommand("Old", "NewPass2", "NewPass2"), CancellationToken.None)).StatusCode.Should().Be(404);

        _userRepoMock.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(new User { UserId = 7, PasswordHash = "OLD_HASH", IsActive = true });
        _passwordHasherMock.Setup(h => h.VerifyPassword("WrongOld", "OLD_HASH")).Returns(false);
        (await _sut.Handle(new ChangePasswordCommand("WrongOld", "NewPass2", "NewPass2"), CancellationToken.None)).StatusCode.Should().Be(400);

        _userRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح تغيير كلمة المرور بتشفير الجديدة وحفظها وتحديث بيانات التدقيق
    [Fact]
    public async Task Handle_WhenValidCurrentPassword_ShouldHashAndSaveNewPassword()
    {
        var user = new User { UserId = 7, PasswordHash = "OLD_HASH", IsActive = true };
        _userRepoMock.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(user);
        _passwordHasherMock.Setup(h => h.VerifyPassword("OldPass1", "OLD_HASH")).Returns(true);

        var result = await _sut.Handle(new ChangePasswordCommand("OldPass1", "NewPass2", "NewPass2"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        user.PasswordHash.Should().Be("NEW_HASH");
        user.LastModified.Should().Be(_fixedNow);
        user.UserModified.Should().Be(7);
        _userRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}