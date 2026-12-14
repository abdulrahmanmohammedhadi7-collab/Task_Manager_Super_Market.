using System.Linq.Expressions;
using Application.Features.Users.Commands.DeactivateUser;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Users.Commands.DeactivateUser;

public class DeactivateUserCommandHandlerTests
{
    private readonly FakeUserRepository _userRepo;
    private readonly FakeGenericRepository<UserRole> _userRoleRepo;
    private readonly Mock<IPeriodRepository> _periodRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly DeactivateUserCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 19, 30, 0);

    public DeactivateUserCommandHandlerTests()
    {
        _userRepo = new FakeUserRepository();
        _userRoleRepo = new FakeGenericRepository<UserRole>();
        _periodRepoMock = new Mock<IPeriodRepository>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(1);
        _periodRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Period, bool>>>())).ReturnsAsync(false);

        _sut = new DeactivateUserCommandHandler(
            _userRepo, _userRoleRepo, _periodRepoMock.Object, _userMock.Object, _dateTimeMock.Object);
    }

    // يفحص منع المدير من تعطيل حسابه الشخصي برمز 400
    [Fact]
    public async Task Handle_WhenAdminTriesToDeactivateSelf_ShouldReturn400Failure()
    {
        var result = await _sut.Handle(new DeactivateUserCommand(1), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("حسابك الشخصي");
    }

    // يفحص منع تعطيل كاشير لديه وردية مفتوحة حالياً برمز 409 دون حفظ
    [Fact]
    public async Task Handle_WhenUserHasOpenPeriod_ShouldReturn409WithoutSaving()
    {
        _userRepo.SetData(new User { UserId = 10, IsActive = true });
        _periodRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Period, bool>>>())).ReturnsAsync(true);

        var result = await _sut.Handle(new DeactivateUserCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("وردية مفتوحة");
        _userRepo.SaveChangesCallCount.Should().Be(0);
    }

    // يفحص منع تعطيل آخر مدير نظام (IsSystem) فعال في السوبرماركت برمز 409
    [Fact]
    public async Task Handle_WhenUserIsLastActiveSystemAdmin_ShouldReturn409WithoutSaving()
    {
        var lastAdmin = new User { UserId = 10, IsActive = true };
        _userRepo.SetData(lastAdmin);
        _userRoleRepo.SetData(new UserRole
        {
            UserId = 10,
            RoleId = 1,
            IsActive = true,
            User = lastAdmin,
            Role = new Role { RoleId = 1, IsSystem = true, IsActive = true }
        });

        var result = await _sut.Handle(new DeactivateUserCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("آخر مدير نظام فعال");
        _userRepo.SaveChangesCallCount.Should().Be(0);
    }

    // يفحص نجاح تعطيل مستخدم عادي (أو مدير مع وجود مدير آخر فعال) وتحديث حقول التعطيل المنطقي والحفظ
    [Fact]
    public async Task Handle_WhenValidUserWithoutOpenPeriod_ShouldDeactivateAndSave()
    {
        var target = new User { UserId = 10, IsActive = true };
        _userRepo.SetData(target);

        var result = await _sut.Handle(new DeactivateUserCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        target.IsActive.Should().BeFalse();
        target.DeactivatedByUserId.Should().Be(1);
        target.DeactivatedDate.Should().Be(_fixedNow);
        target.LastModified.Should().Be(_fixedNow);
        target.UserModified.Should().Be(1);
        _userRepo.SaveChangesCallCount.Should().Be(1);
    }

    private class FakeUserRepository : FakeGenericRepository<User>
    {
        public override Task<User?> GetByIdAsync(int id) =>
            Task.FromResult(Store.FirstOrDefault(u => u.UserId == id));
    }
}