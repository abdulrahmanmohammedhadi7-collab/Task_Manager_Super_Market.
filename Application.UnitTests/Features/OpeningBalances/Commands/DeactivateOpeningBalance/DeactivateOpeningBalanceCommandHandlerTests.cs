using Application.Features.OpeningBalances.Commands.DeactivateOpeningBalance;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.OpeningBalances.Commands.DeactivateOpeningBalance;

public class DeactivateOpeningBalanceCommandHandlerTests
{
    private readonly Mock<IOpeningBalanceRepository> _obRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly DeactivateOpeningBalanceCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 29, 12, 0, 0);

    public DeactivateOpeningBalanceCommandHandlerTests()
    {
        _obRepoMock = new Mock<IOpeningBalanceRepository>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _obRepoMock.Setup(r => r.HasFinancialTransactionsAsync(It.IsAny<int?>(), It.IsAny<int?>())).ReturnsAsync(false);

        _sut = new DeactivateOpeningBalanceCommandHandler(_obRepoMock.Object, _userMock.Object, _dateTimeMock.Object);
    }

    // يفحص إرجاع 404 بدلاً من NullReferenceException عند عدم وجود الرصيد حتى مع تمرير CustomerId (اختبار للإصلاح الحرج!)
    [Fact]
    public async Task Handle_WhenOpeningBalanceNotFoundWithCustomerIdProvided_ShouldReturn404NotThrowNullReference()
    {
        _obRepoMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((OpeningBalance?)null);

        var result = await _sut.Handle(new DeactivateOpeningBalanceCommand(99, CustomerId: 10, SupplierId: null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }

    // يفحص إرجاع 403 عند عدم تطابق الملكية، وSuccessWithNote إذا كان معطلاً مسبقاً، و400 عند وجود حركات مالية
    [Fact]
    public async Task Handle_WhenOwnershipMismatchOrAlreadyInactiveOrHasTransactions_ShouldNotSave()
    {
        _obRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new OpeningBalance { BalanceId = 1, CustomerId = 10, IsActive = true });
        (await _sut.Handle(new DeactivateOpeningBalanceCommand(1, CustomerId: 99, SupplierId: null), CancellationToken.None)).StatusCode.Should().Be(403);

        _obRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new OpeningBalance { BalanceId = 1, CustomerId = 10, IsActive = false });
        var already = await _sut.Handle(new DeactivateOpeningBalanceCommand(1, CustomerId: 10, SupplierId: null), CancellationToken.None);
        already.IsSuccess.Should().BeTrue();
        already.WasAlreadyInRequestedState.Should().BeTrue();

        _obRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new OpeningBalance { BalanceId = 1, CustomerId = 10, IsActive = true });
        _obRepoMock.Setup(r => r.HasFinancialTransactionsAsync(null, 10)).ReturnsAsync(true);
        (await _sut.Handle(new DeactivateOpeningBalanceCommand(1, CustomerId: 10, SupplierId: null), CancellationToken.None)).StatusCode.Should().Be(400);

        _obRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح تعطيل الرصيد الافتتاحي وتحديث حقول التدقيق والحفظ
    [Fact]
    public async Task Handle_WhenValidAndNoFinancialTransactions_ShouldDeactivateAndSave()
    {
        var ob = new OpeningBalance { BalanceId = 1, SupplierId = 20, IsActive = true };
        _obRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(ob);

        var result = await _sut.Handle(new DeactivateOpeningBalanceCommand(1, CustomerId: null, SupplierId: 20), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        ob.IsActive.Should().BeFalse();
        ob.DeactivatedByUserId.Should().Be(7);
        ob.DeactivatedDate.Should().Be(_fixedNow);
        ob.LastModified.Should().Be(_fixedNow);
        ob.UserModified.Should().Be(7);
        _obRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}