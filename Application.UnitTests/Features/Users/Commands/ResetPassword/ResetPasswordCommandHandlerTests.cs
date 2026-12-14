using Application.Features.Users.Commands.ResetPassword;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Users.Commands.ResetPassword;

public class ResetPasswordCommandHandlerTests
{
    private readonly Mock<IGenericRepository<User>> _userRepoMock;
    private readonly Mock<IPasswordHasher> _passwordHasherMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly ResetPasswordCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 19, 0, 0);

    public ResetPasswordCommandHandlerTests()
    {
        _userRepoMock = new Mock<IGenericRepository<User>>();
        _passwordHasherMock = new Mock<IPasswordHasher>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(1);
        _passwordHasherMock.Setup(h => h.HashPassword("Reset@123")).Returns("RESET_HASH");

        _sut = new ResetPasswordCommandHandler(
            _userRepoMock.Object, _passwordHasherMock.Object, _userMock.Object, _dateTimeMock.Object);
    }

    // يفحص الرفض برمز 401 للمدير غير الصالح و404 للمستخدم غير الموجود
    [Fact]
    public async Task Handle_WhenInvalidAdminOrUserNotFound_ShouldFailWithoutSaving()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new ResetPasswordCommand(10, "Reset@123"), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(1);

        _userRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync((User?)null);
        (await _sut.Handle(new ResetPasswordCommand(10, "Reset@123"), CancellationToken.None)).StatusCode.Should().Be(404);
        _userRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص تشفير كلمة المرور الجديدة وتصفير عداد المحاولات الخاطئة وتحديث التدقيق والحفظ
    [Fact]
    public async Task Handle_WhenValidUser_ShouldHashPasswordResetFailedAttemptsAndSave()
    {
        var user = new User { UserId = 10, PasswordHash = "OLD", FailedLoginAttempts = 4 };
        _userRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(user);

        var result = await _sut.Handle(new ResetPasswordCommand(10, "Reset@123"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        user.PasswordHash.Should().Be("RESET_HASH");
        user.FailedLoginAttempts.Should().Be(0);
        user.LastModified.Should().Be(_fixedNow);
        user.UserModified.Should().Be(1);
        _userRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}