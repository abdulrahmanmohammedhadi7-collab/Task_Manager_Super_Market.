using Application.Features.Users.Commands.ReactivateUser;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Users.Commands.ReactivateUser;

public class ReactivateUserCommandHandlerTests
{
    private readonly Mock<IGenericRepository<User>> _userRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly ReactivateUserCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 20, 0, 0);

    public ReactivateUserCommandHandlerTests()
    {
        _userRepoMock = new Mock<IGenericRepository<User>>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(1);

        _sut = new ReactivateUserCommandHandler(_userRepoMock.Object, _userMock.Object, _dateTimeMock.Object);
    }

    // يفحص الرفض برمز 401/404/409 عند مدير غير صالح أو مستخدم غير موجود أو مفعّل بالفعل
    [Fact]
    public async Task Handle_WhenInvalidAdminOrMissingOrAlreadyActive_ShouldFail()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new ReactivateUserCommand(10), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(1);

        _userRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync((User?)null);
        (await _sut.Handle(new ReactivateUserCommand(10), CancellationToken.None)).StatusCode.Should().Be(404);

        _userRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new User { UserId = 10, IsActive = true });
        (await _sut.Handle(new ReactivateUserCommand(10), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص نجاح إعادة تفعيل مستخدم محظور وتصفير FailedLoginAttempts وبيانات التعطيل والحفظ
    [Fact]
    public async Task Handle_WhenLockedOutUser_ShouldReactivateResetFailedAttemptsAndSave()
    {
        var user = new User
        {
            UserId = 10,
            IsActive = false,
            FailedLoginAttempts = 5,
            DeactivatedByUserId = 10,
            DeactivatedDate = _fixedNow.AddHours(-2)
        };
        _userRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(user);

        var result = await _sut.Handle(new ReactivateUserCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        user.IsActive.Should().BeTrue();
        user.FailedLoginAttempts.Should().Be(0); // فك الحظر
        user.DeactivatedByUserId.Should().BeNull();
        user.DeactivatedDate.Should().BeNull();
        user.LastModified.Should().Be(_fixedNow);
        user.UserModified.Should().Be(1);
        _userRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}