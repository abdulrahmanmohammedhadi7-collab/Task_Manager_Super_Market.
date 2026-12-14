using System.Linq.Expressions;
using Application.Features.Locations.Commands.DeactivateLocation;
using Application.Features.Locations.Commands.ReactivateLocation;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Locations.Commands.DeactivateLocation;

public class DeactivateAndReactivateLocationTests
{
    private readonly Mock<ILocationRepository> _repoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly DateTime _fixedNow = new(2026, 3, 30, 10, 30, 0);

    public DeactivateAndReactivateLocationTests()
    {
        _repoMock = new Mock<ILocationRepository>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _userMock.Setup(u => u.UserId).Returns(7);
        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
    }

    // يفحص منع تعطيل الموقع عند عدم وجوده (404)، أو تعطيله مسبقاً (409)، أو وجود تعارضات (409)، ونجاحه عند خلوه من التعارضات
    [Fact]
    public async Task Deactivate_ShouldHandleMissingConflictAndSuccess()
    {
        var sut = new DeactivateLocationCommandHandler(_repoMock.Object, _userMock.Object, _dateTimeMock.Object);

        _repoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Location, bool>>>())).ReturnsAsync((Location?)null);
        (await sut.Handle(new DeactivateLocationCommand(1), CancellationToken.None)).StatusCode.Should().Be(404);

        _repoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Location, bool>>>())).ReturnsAsync(new Location { LocationId = 1, IsActive = false });
        (await sut.Handle(new DeactivateLocationCommand(1), CancellationToken.None)).StatusCode.Should().Be(409);

        var active = new Location { LocationId = 1, IsActive = true };
        _repoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Location, bool>>>())).ReturnsAsync(active);
        _repoMock.Setup(r => r.GetDeactivationConflictReasonAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync("وجود أرصدة");
        (await sut.Handle(new DeactivateLocationCommand(1), CancellationToken.None)).StatusCode.Should().Be(409);

        _repoMock.Setup(r => r.GetDeactivationConflictReasonAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);
        var ok = await sut.Handle(new DeactivateLocationCommand(1), CancellationToken.None);
        ok.IsSuccess.Should().BeTrue();
        active.IsActive.Should().BeFalse();
        active.DeactivatedDate.Should().Be(_fixedNow);
    }

    // يفحص إعادة تفعيل موقع معطل وتصفير حقول التعطيل، ورفض إعادة تفعيل موقع مفعل بالفعل (409)
    [Fact]
    public async Task Reactivate_ShouldHandleAlreadyActiveAndSuccess()
    {
        var sut = new ReactivateLocationCommandHandler(_repoMock.Object, _userMock.Object, _dateTimeMock.Object);

        _repoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Location, bool>>>())).ReturnsAsync(new Location { LocationId = 1, IsActive = true });
        (await sut.Handle(new ReactivateLocationCommand(1), CancellationToken.None)).StatusCode.Should().Be(409);

        var inactive = new Location { LocationId = 1, IsActive = false, DeactivatedByUserId = 1, DeactivatedDate = _fixedNow.AddDays(-2) };
        _repoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Location, bool>>>())).ReturnsAsync(inactive);

        var ok = await sut.Handle(new ReactivateLocationCommand(1), CancellationToken.None);
        ok.IsSuccess.Should().BeTrue();
        inactive.IsActive.Should().BeTrue();
        inactive.DeactivatedByUserId.Should().BeNull();
        inactive.DeactivatedDate.Should().BeNull();
    }
}