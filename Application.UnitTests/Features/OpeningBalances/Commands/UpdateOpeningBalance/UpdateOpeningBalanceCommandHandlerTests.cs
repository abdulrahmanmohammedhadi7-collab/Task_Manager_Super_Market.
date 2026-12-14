using Application.Features.OpeningBalances.Commands.UpdateOpeningBalance;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.OpeningBalances.Commands.UpdateOpeningBalance;

public class UpdateOpeningBalanceCommandHandlerTests
{
    private readonly Mock<IOpeningBalanceRepository> _obRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly UpdateOpeningBalanceCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 29, 11, 30, 0);

    public UpdateOpeningBalanceCommandHandlerTests()
    {
        _obRepoMock = new Mock<IOpeningBalanceRepository>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _obRepoMock.Setup(r => r.HasFinancialTransactionsAsync(It.IsAny<int?>(), It.IsAny<int?>())).ReturnsAsync(false);

        _sut = new UpdateOpeningBalanceCommandHandler(_obRepoMock.Object, _userMock.Object, _dateTimeMock.Object);
    }

    // يفحص إرجاع 404 بدلاً من NullReferenceException عند عدم وجود الرصيد حتى مع تمرير CustomerId (اختبار للإصلاح الحرج!)
    [Fact]
    public async Task Handle_WhenOpeningBalanceNotFoundWithCustomerIdProvided_ShouldReturn404NotThrowNullReference()
    {
        _obRepoMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((OpeningBalance?)null);

        var result = await _sut.Handle(new UpdateOpeningBalanceCommand(99, 5_000m, CustomerId: 10, SupplierId: null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }

    // يفحص رفض التعديل برمز 403 إذا كان سجل الرصيد الافتتاحي لا يتبع للعميل أو المورد المرسل
    [Fact]
    public async Task Handle_WhenOwnershipMismatch_ShouldReturn403Failure()
    {
        _obRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new OpeningBalance { BalanceId = 1, CustomerId = 10, IsActive = true });

        var result = await _sut.Handle(new UpdateOpeningBalanceCommand(1, 5_000m, CustomerId: 99, SupplierId: null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(403);
    }

    // يفحص منع تعديل الرصيد الافتتاحي برمز 400 إذا كانت هناك حركات مالية مسجلة مسبقاً للحساب أو كان معطلاً
    [Fact]
    public async Task Handle_WhenInactiveOrHasFinancialTransactions_ShouldReturn400WithoutSaving()
    {
        _obRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new OpeningBalance { BalanceId = 1, CustomerId = 10, CurrencyId = CurrencyConsts.YER, IsActive = false });
        (await _sut.Handle(new UpdateOpeningBalanceCommand(1, 5_000m, 10, null), CancellationToken.None)).StatusCode.Should().Be(400);

        _obRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new OpeningBalance { BalanceId = 1, CustomerId = 10, CurrencyId = CurrencyConsts.YER, IsActive = true });
        _obRepoMock.Setup(r => r.HasFinancialTransactionsAsync(null, 10)).ReturnsAsync(true);
        (await _sut.Handle(new UpdateOpeningBalanceCommand(1, 5_000m, 10, null), CancellationToken.None)).ErrorMessage.Should().Contain("حركات مالية");

        _obRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح تعديل مبلغ الرصيد الافتتاحي وتقريبه لخانتين عشريتين وتحديث التدقيق والحفظ
    [Fact]
    public async Task Handle_WhenValidAndNoTransactions_ShouldUpdateAmountAndSave()
    {
        var ob = new OpeningBalance { BalanceId = 1, CustomerId = 10, Amount = 1_000m, CurrencyId = CurrencyConsts.YER, IsActive = true };
        _obRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(ob);

        var result = await _sut.Handle(new UpdateOpeningBalanceCommand(1, 3_500.556m, 10, null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        ob.Amount.Should().Be(3_500.56m);
        ob.LastModified.Should().Be(_fixedNow);
        ob.UserModified.Should().Be(7);
        _obRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}