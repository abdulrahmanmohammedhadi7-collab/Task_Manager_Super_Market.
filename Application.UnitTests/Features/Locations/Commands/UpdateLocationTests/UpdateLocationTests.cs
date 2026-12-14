using System.Linq.Expressions;
using Application.Features.Locations.Commands.UpdateLocation;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Locations.Commands.UpdateLocation;

public class UpdateLocationValidatorTests
{
    private readonly Mock<IGenericRepository<Location>> _repoMock;
    private readonly UpdateLocationValidator _validator;

    public UpdateLocationValidatorTests()
    {
        _repoMock = new Mock<IGenericRepository<Location>>();
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Location, bool>>>())).ReturnsAsync(false);
        _validator = new UpdateLocationValidator(_repoMock.Object);
    }

    // يفحص نجاح التحقق عند تعديل موقع ببيانات صالحة والسماح ببقاء نفس اسمه لنفس الموقع
    [Fact]
    public async Task ValidateAsync_WhenValid_ShouldBeValid()
    {
        var self = new Location { LocationId = 1, LocationName = "فرع حدة" };
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Location, bool>>>()))
            .ReturnsAsync((Expression<Func<Location, bool>> pred) => pred.Compile()(self));

        (await _validator.ValidateAsync(new UpdateLocationCommand(1, "فرع حدة", LocationTypes.Branch))).IsValid.Should().BeTrue();
    }

    // يفحص رفض التعديل عند معرف <= 0 أو نوع غير صالح أو اسم مكرر لموقع آخر
    [Fact]
    public async Task ValidateAsync_WhenInvalidOrDuplicate_ShouldFail()
    {
        (await _validator.ValidateAsync(new UpdateLocationCommand(0, "فرع", LocationTypes.Branch))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new UpdateLocationCommand(1, "فرع", "INVALID"))).IsValid.Should().BeFalse();

        var other = new Location { LocationId = 99, LocationName = "فرع حدة" };
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Location, bool>>>()))
            .ReturnsAsync((Expression<Func<Location, bool>> pred) => pred.Compile()(other));
        (await _validator.ValidateAsync(new UpdateLocationCommand(1, "فرع حدة", LocationTypes.Branch))).IsValid.Should().BeFalse();
    }
}

public class UpdateLocationCommandHandlerTests
{
    private readonly Mock<ILocationRepository> _locationRepoMock;
    private readonly Mock<IGenericRepository<Register>> _registerRepoMock;
    private readonly Mock<IPeriodRepository> _periodRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly UpdateLocationCommandHandler _sut;

    public UpdateLocationCommandHandlerTests()
    {
        _locationRepoMock = new Mock<ILocationRepository>();
        _registerRepoMock = new Mock<IGenericRepository<Register>>();
        _periodRepoMock = new Mock<IPeriodRepository>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _userMock.Setup(u => u.UserId).Returns(7);
        _dateTimeMock.Setup(d => d.Now).Returns(new DateTime(2026, 3, 30, 10, 0, 0));
        _registerRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Register, bool>>>())).ReturnsAsync(false);
        _periodRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Period, bool>>>())).ReturnsAsync(false);
        _locationRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Location, bool>>>())).ReturnsAsync(true);
        _locationRepoMock.Setup(r => r.HasWarehouseHistoryAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        _sut = new UpdateLocationCommandHandler(
            _locationRepoMock.Object, _registerRepoMock.Object, _periodRepoMock.Object,
            _userMock.Object, _dateTimeMock.Object);
    }

    // يفحص منع تحويل فرع بيع إلى مخزن برمز 409 عند وجود أجهزة كاشير أو ورديات سابقة أو كونه آخر فرع بيع فعال
    [Fact]
    public async Task Handle_WhenConvertingBranchToWarehouseWithRegistersPeriodsOrLastBranch_ShouldReturn409()
    {
        _locationRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Location, bool>>>()))
            .ReturnsAsync(new Location { LocationId = 1, LocationType = LocationTypes.Branch, IsActive = true });

        _registerRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Register, bool>>>())).ReturnsAsync(true);
        (await _sut.Handle(new UpdateLocationCommand(1, "مخزن", LocationTypes.Warehouse), CancellationToken.None)).StatusCode.Should().Be(409);
        _registerRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Register, bool>>>())).ReturnsAsync(false);

        _periodRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Period, bool>>>())).ReturnsAsync(true);
        (await _sut.Handle(new UpdateLocationCommand(1, "مخزن", LocationTypes.Warehouse), CancellationToken.None)).StatusCode.Should().Be(409);
        _periodRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Period, bool>>>())).ReturnsAsync(false);

        _locationRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Location, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new UpdateLocationCommand(1, "مخزن", LocationTypes.Warehouse), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص منع تحويل مخزن إلى فرع بيع برمز 409 إذا كان له تاريخ مخزني، ونجاح التحويل إذا كان خالياً من التاريخ
    [Fact]
    public async Task Handle_WhenConvertingWarehouseToBranch_ShouldRespectWarehouseHistory()
    {
        var wh = new Location { LocationId = 2, LocationName = "مخزن1", LocationType = LocationTypes.Warehouse, IsActive = true };
        _locationRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Location, bool>>>())).ReturnsAsync(wh);

        _locationRepoMock.Setup(r => r.HasWarehouseHistoryAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        (await _sut.Handle(new UpdateLocationCommand(2, "فرع جديد", LocationTypes.Branch), CancellationToken.None)).StatusCode.Should().Be(409);

        _locationRepoMock.Setup(r => r.HasWarehouseHistoryAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var ok = await _sut.Handle(new UpdateLocationCommand(2, "  فرع جديد  ", "branch"), CancellationToken.None);
        ok.IsSuccess.Should().BeTrue();
        wh.LocationType.Should().Be(LocationTypes.Branch);
        wh.LocationName.Should().Be("فرع جديد");
    }
}