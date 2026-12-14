using System.Linq.Expressions;
using Application.Features.Registers.Commands.CreateRegister;
using Application.Features.Registers.Commands.DeactivateRegister;
using Application.Features.Registers.Commands.ReactivateRegister;
using Application.Features.Registers.Commands.UpdateRegister;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Registers;

public class RegistersValidatorsTests
{
    // يفحص قواعد التحقق لإنشاء وتعديل جهاز الكاشير (الاسم، الفرع، ومنع تكرار الاسم في نفس الفرع)
    [Fact]
    public async Task CreateAndUpdateRegisterValidators_ShouldValidateFieldsAndUniquenessPerBranch()
    {
        var repoMock = new Mock<IGenericRepository<Register>>();
        repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Register, bool>>>())).ReturnsAsync(false);

        var createVal = new CreateRegisterValidator(repoMock.Object);
        (await createVal.ValidateAsync(new CreateRegisterCommand("كاشير 1", 1))).IsValid.Should().BeTrue();
        (await createVal.ValidateAsync(new CreateRegisterCommand("ك1", 1))).IsValid.Should().BeFalse();
        (await createVal.ValidateAsync(new CreateRegisterCommand("كاشير 1", 0))).IsValid.Should().BeFalse();

        repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Register, bool>>>())).ReturnsAsync(true);
        (await createVal.ValidateAsync(new CreateRegisterCommand("كاشير 1", 1))).IsValid.Should().BeFalse();

        var self = new Register { RegisterId = 5, LocationId = 1, RegisterName = "كاشير 1" };
        repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Register, bool>>>()))
            .ReturnsAsync((Expression<Func<Register, bool>> pred) => pred.Compile()(self));

        var updateVal = new UpdateRegisterValidator(repoMock.Object);
        (await updateVal.ValidateAsync(new UpdateRegisterCommand(5, "كاشير 1", 1))).IsValid.Should().BeTrue();
    }
}

public class RegistersHandlersTests
{
    private readonly FakeGenericRepository<Register> _registerRepo = new();
    private readonly FakeGenericRepository<Location> _locationRepo = new();
    private readonly Mock<IPeriodRepository> _periodRepoMock = new();
    private readonly Mock<ICurrentUserService> _userMock = new();
    private readonly Mock<IDateTimeProvider> _dateTimeMock = new();
    private readonly DateTime _fixedNow = new(2026, 3, 30, 11, 0, 0);

    public RegistersHandlersTests()
    {
        _userMock.Setup(u => u.UserId).Returns(7);
        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _periodRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Period, bool>>>())).ReturnsAsync(false);
    }

    // يفحص CreateRegister: منع ربط كاشير بمخزن (400) أو فرع معطل (400)، ونجاحه على فرع بيع (BRANCH) برمز 201
    [Fact]
    public async Task CreateRegister_ShouldAllowOnlyActiveBranchAndRejectWarehouse()
    {
        var sut = new CreateRegisterCommandHandler(_registerRepo, _locationRepo, _userMock.Object, _dateTimeMock.Object);

        // مخزن -> 400
        _locationRepo.SetData(new Location { LocationId = 2, LocationType = LocationTypes.Warehouse, IsActive = true });
        (await sut.Handle(new CreateRegisterCommand("كاشير 1", 2), CancellationToken.None)).StatusCode.Should().Be(400);

        // فرع معطل -> 400
        _locationRepo.SetData(new Location { LocationId = 1, LocationType = LocationTypes.Branch, IsActive = false });
        (await sut.Handle(new CreateRegisterCommand("كاشير 1", 1), CancellationToken.None)).StatusCode.Should().Be(400);

        // فرع نشط -> 201
        _locationRepo.SetData(new Location { LocationId = 1, LocationType = LocationTypes.Branch, IsActive = true });
        _registerRepo.OnAdd = r => r.RegisterId = 10;
        var res = await sut.Handle(new CreateRegisterCommand("  كاشير 1  ", 1), CancellationToken.None);

        res.IsSuccess.Should().BeTrue();
        res.StatusCode.Should().Be(201);
        _registerRepo.AddedItems[0].RegisterName.Should().Be("كاشير 1");
        _registerRepo.SaveChangesCallCount.Should().Be(1);
    }

    // يفحص UpdateRegister: رفض الربط بمخزن (400) أو تعديل جهاز معطل (400)، ونجاح تعديل جهاز فعال على فرع نشط
    [Fact]
    public async Task UpdateRegister_ShouldValidateBranchAndActiveState()
    {
        var sut = new UpdateRegisterCommandHandler(_registerRepo, _locationRepo, _periodRepoMock.Object, _userMock.Object, _dateTimeMock.Object);
        _locationRepo.SetData(new Location { LocationId = 1, LocationType = LocationTypes.Branch, IsActive = true });

        var inactiveReg = new Register { RegisterId = 5, LocationId = 1, RegisterName = "قديم", IsActive = false };
        _registerRepo.SetData(inactiveReg);
        (await sut.Handle(new UpdateRegisterCommand(5, "جديد", 1), CancellationToken.None)).StatusCode.Should().Be(400);

        var activeReg = new Register { RegisterId = 5, LocationId = 1, RegisterName = "قديم", IsActive = true };
        _registerRepo.SetData(activeReg);
        var ok = await sut.Handle(new UpdateRegisterCommand(5, "  كاشير رئيسي  ", 1), CancellationToken.None);

        ok.IsSuccess.Should().BeTrue();
        activeReg.RegisterName.Should().Be("كاشير رئيسي");
    }

    // يفحص DeactivateRegister: منع التعطيل برمز 409 عند وجود وردية مفتوحة، ونجاحه عند خلوه من الورديات المفتوحة
    [Fact]
    public async Task DeactivateRegister_ShouldBlockWhenOpenPeriodExistsAndSucceedOtherwise()
    {
        var sut = new DeactivateRegisterCommandHandler(_registerRepo, _periodRepoMock.Object, _userMock.Object, _dateTimeMock.Object);
        var reg = new Register { RegisterId = 5, IsActive = true };
        _registerRepo.SetData(reg);

        _periodRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Period, bool>>>())).ReturnsAsync(true);
        (await sut.Handle(new DeactivateRegisterCommand(5), CancellationToken.None)).StatusCode.Should().Be(409);

        _periodRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Period, bool>>>())).ReturnsAsync(false);
        var ok = await sut.Handle(new DeactivateRegisterCommand(5), CancellationToken.None);
        ok.IsSuccess.Should().BeTrue();
        reg.IsActive.Should().BeFalse();
        reg.DeactivatedDate.Should().Be(_fixedNow);
    }

    // يفحص ReactivateRegister: منع التفعيل إذا كان الفرع الأب معطلاً (400)، ونجاحه إذا كان الفرع نشطاً
    [Fact]
    public async Task ReactivateRegister_ShouldRequireActiveBranch()
    {
        var sut = new ActivateRegisterCommandHandler(_registerRepo, _locationRepo, _userMock.Object, _dateTimeMock.Object);
        var reg = new Register { RegisterId = 5, LocationId = 1, IsActive = false, DeactivatedDate = _fixedNow.AddDays(-1) };
        _registerRepo.SetData(reg);

        _locationRepo.SetData(new Location { LocationId = 1, LocationType = LocationTypes.Branch, IsActive = false });
        (await sut.Handle(new ReactivateRegisterCommand(5), CancellationToken.None)).StatusCode.Should().Be(400);

        _locationRepo.SetData(new Location { LocationId = 1, LocationType = LocationTypes.Branch, IsActive = true });
        var ok = await sut.Handle(new ReactivateRegisterCommand(5), CancellationToken.None);
        ok.IsSuccess.Should().BeTrue();
        reg.IsActive.Should().BeTrue();
        reg.DeactivatedDate.Should().BeNull();
    }
}