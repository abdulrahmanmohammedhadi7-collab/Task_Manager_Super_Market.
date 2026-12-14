using Application.Features.Roles.Commands.CreateRole;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Roles.Commands.CreateRole;

public class CreateRoleCommandHandlerTests
{
    private readonly FakeGenericRepository<Role> _roleRepo;
    private readonly FakeGenericRepository<Permission> _permissionRepo;
    private readonly FakeGenericRepository<RolePermission> _rolePermRepo;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly CreateRoleCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 29, 9, 0, 0);

    public CreateRoleCommandHandlerTests()
    {
        _roleRepo = new FakeGenericRepository<Role>();
        _permissionRepo = new FakeGenericRepository<Permission>(
            new Permission { PermissionId = 1, IsActive = true },
            new Permission { PermissionId = 2, IsActive = true });
        _rolePermRepo = new FakeGenericRepository<RolePermission>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(1);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _sut = new CreateRoleCommandHandler(
            _roleRepo, _permissionRepo, _rolePermRepo, _userMock.Object, _dateTimeMock.Object, _unitOfWorkMock.Object);
    }

    // يفحص الرفض برمز 401 للمستخدم غير الصالح و400 إذا كانت إحدى الصلاحيات غير موجودة أو معطلة
    [Fact]
    public async Task Handle_WhenInvalidUserOrInactivePermission_ShouldFailWithoutOpeningTransaction()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new CreateRoleCommand("مشرف", new[] { 1 }), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(1);

        var badPermRes = await _sut.Handle(new CreateRoleCommand("مشرف", new[] { 1, 99 }), CancellationToken.None);
        badPermRes.StatusCode.Should().Be(400);
        badPermRes.ErrorMessage.Should().Contain("الصلاحيات");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص إنشاء الدور الوظيفي وربطه بجميع الصلاحيات الفريدة وحفظه واعتماد Commit برمز 201
    [Fact]
    public async Task Handle_WhenValidRequest_ShouldCreateRoleAndRolePermissionsAndCommit201()
    {
        _roleRepo.OnAdd = r => r.RoleId = 15;

        var result = await _sut.Handle(new CreateRoleCommand("  مشرف مبيعات  ", new[] { 1, 2, 2 }), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(15);

        _roleRepo.AddedItems.Should().ContainSingle();
        _roleRepo.AddedItems[0].RoleName.Should().Be("مشرف مبيعات");
        _roleRepo.AddedItems[0].IsSystem.Should().BeFalse();

        _rolePermRepo.AddedItems.Should().HaveCount(2);
        _rolePermRepo.AddedItems.Select(rp => rp.PermissionId).Should().BeEquivalentTo(new[] { 1, 2 });
        _rolePermRepo.AddedItems.Should().OnlyContain(rp => rp.RoleId == 15 && rp.IsActive);

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص عمل Rollback وإرجاع 500 عند حدوث استثناء مفاجئ أثناء الحفظ
    [Fact]
    public async Task Handle_WhenExceptionOccurs_ShouldRollbackAndReturn500()
    {
        _unitOfWorkMock.Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new Exception("DB Error"));

        var result = await _sut.Handle(new CreateRoleCommand("مشرف", new[] { 1 }), CancellationToken.None);

        result.StatusCode.Should().Be(500);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }
}