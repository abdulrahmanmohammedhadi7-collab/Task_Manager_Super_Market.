using Application.Features.FinancialAccounts.Commands.DeactivateAccount;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.FinancialAccounts.Commands.DeactivateAccount;

public class DeactivateFinancialAccountCommandHandlerTests
{
    private readonly Mock<IFinancialAccountRepository> _accountRepoMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly DeactivateFinancialAccountCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 29, 16, 0, 0);

    public DeactivateFinancialAccountCommandHandlerTests()
    {
        _accountRepoMock = new Mock<IFinancialAccountRepository>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _accountRepoMock
            .Setup(r => r.GetAccountBalancesAsync(It.IsAny<IEnumerable<int>>()))
            .ReturnsAsync(new Dictionary<int, decimal> { [4] = 0m });

        _sut = new DeactivateFinancialAccountCommandHandler(_accountRepoMock.Object, _dateTimeMock.Object, _userMock.Object);
    }

    // يفحص الرفض برمز 401/404/409 عند مستخدم غير صالح أو حساب غير موجود أو معطّل مسبقاً
    [Fact]
    public async Task Handle_WhenInvalidUserOrMissingOrAlreadyInactive_ShouldReturnFailure()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new DeactivateFinancialAccountCommand(4), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(7);

        _accountRepoMock.Setup(r => r.GetByIdAsync(4)).ReturnsAsync((FinancialAccount?)null);
        (await _sut.Handle(new DeactivateFinancialAccountCommand(4), CancellationToken.None)).StatusCode.Should().Be(404);

        _accountRepoMock.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(new FinancialAccount { AccountId = 4, IsActive = false });
        (await _sut.Handle(new DeactivateFinancialAccountCommand(4), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص منع تعطيل حساب أساسي محمي (IsSystem) برمز 400، ومنع تعطيل حساب رصيده لا يساوي صفراً برمز 409
    [Fact]
    public async Task Handle_WhenSystemAccountOrNonZeroBalance_ShouldFailWithoutSaving()
    {
        _accountRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new FinancialAccount { AccountId = 1, IsSystem = true, IsActive = true });
        (await _sut.Handle(new DeactivateFinancialAccountCommand(1), CancellationToken.None)).StatusCode.Should().Be(400);

        _accountRepoMock.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(new FinancialAccount { AccountId = 4, IsSystem = false, IsActive = true });
        _accountRepoMock.Setup(r => r.GetAccountBalancesAsync(It.IsAny<IEnumerable<int>>()))
            .ReturnsAsync(new Dictionary<int, decimal> { [4] = 25_000m });
        (await _sut.Handle(new DeactivateFinancialAccountCommand(4), CancellationToken.None)).StatusCode.Should().Be(409);

        _accountRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح تعطيل حساب مالي غير نظامي رصيده صفراً وتحديث بيانات التدقيق والحفظ
    [Fact]
    public async Task Handle_WhenCustomAccountHasZeroBalance_ShouldDeactivateAndSave()
    {
        var acc = new FinancialAccount { AccountId = 4, IsSystem = false, IsActive = true };
        _accountRepoMock.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(acc);

        var result = await _sut.Handle(new DeactivateFinancialAccountCommand(4), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        acc.IsActive.Should().BeFalse();
        acc.DeactivatedByUserId.Should().Be(7);
        acc.DeactivatedDate.Should().Be(_fixedNow);
        _accountRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}