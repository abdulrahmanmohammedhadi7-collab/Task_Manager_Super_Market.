using System.Linq.Expressions;
using Application.Features.FinancialAccounts.Commands.UpdateAccount;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.FinancialAccounts.Commands.UpdateAccount;

public class UpdateFinancialAccountCommandHandlerTests
{
    private readonly Mock<IFinancialAccountRepository> _accountRepoMock;
    private readonly Mock<IGenericRepository<AccountType>> _typeRepoMock;
    private readonly Mock<IGenericRepository<Currency>> _currencyRepoMock;
    private readonly Mock<IGenericRepository<CashTransaction>> _cashRepoMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly UpdateFinancialAccountCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 29, 15, 30, 0);

    public UpdateFinancialAccountCommandHandlerTests()
    {
        _accountRepoMock = new Mock<IFinancialAccountRepository>();
        _typeRepoMock = new Mock<IGenericRepository<AccountType>>();
        _currencyRepoMock = new Mock<IGenericRepository<Currency>>();
        _cashRepoMock = new Mock<IGenericRepository<CashTransaction>>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _cashRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>())).ReturnsAsync(false);
        _typeRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<AccountType, bool>>>())).ReturnsAsync(true);
        _currencyRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Currency, bool>>>())).ReturnsAsync(true);

        _sut = new UpdateFinancialAccountCommandHandler(
            _accountRepoMock.Object, _typeRepoMock.Object, _currencyRepoMock.Object,
            _cashRepoMock.Object, _dateTimeMock.Object, _userMock.Object);
    }

    // يفحص منع تغيير نوع أو عملة حساب مالي أساسي (IsSystem) برمز 400، ومنع تغييرهما برمز 409 عند وجود حركات مالية تاريخية
    [Fact]
    public async Task Handle_WhenChangingTypeOrCurrencyOnSystemOrUsedAccount_ShouldFailWithoutSaving()
    {
        // System account -> 400
        _accountRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new FinancialAccount { AccountId = 1, AccountTypeId = 1, BaseCurrencyId = 1, IsSystem = true, IsActive = true });
        (await _sut.Handle(new UpdateFinancialAccountCommand(1, "الصندوق", AccountTypeConsts.Bank, 1), CancellationToken.None)).StatusCode.Should().Be(400);

        // Used account -> 409
        _accountRepoMock.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(new FinancialAccount { AccountId = 4, AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = 1, IsSystem = false, IsActive = true });
        _cashRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>())).ReturnsAsync(true);
        (await _sut.Handle(new UpdateFinancialAccountCommand(4, "بنك", AccountTypeConsts.Credit, 1), CancellationToken.None)).StatusCode.Should().Be(409);

        _accountRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص السماح بتعديل اسم حساب أساسي أو مستخدم في حركات مالية طالما لم يتغير نوعه أو عملته
    [Fact]
    public async Task Handle_WhenOnlyAccountNameChangedOnUsedAccount_ShouldSucceedWithoutCheckingTransactions()
    {
        var acc = new FinancialAccount { AccountId = 4, AccountName = "اسم قديم", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = 1, IsSystem = false, IsActive = true };
        _accountRepoMock.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(acc);

        var result = await _sut.Handle(new UpdateFinancialAccountCommand(4, "  بنك الكريمي الجديد  ", AccountTypeConsts.Bank, 1), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        acc.AccountName.Should().Be("بنك الكريمي الجديد");
        acc.LastModified.Should().Be(_fixedNow);
        _cashRepoMock.Verify(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>()), Times.Never);
        _accountRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    // يفحص نجاح تغيير نوع وعملة حساب غير مستخدم بعد التحقق من فعالية النوع والعملة الجديدين
    [Fact]
    public async Task Handle_WhenUnusedAccountChangesTypeAndCurrencyToActiveOnes_ShouldUpdateAndSave()
    {
        var acc = new FinancialAccount { AccountId = 6, AccountName = "حساب جديد", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = 1, IsSystem = false, IsActive = true };
        _accountRepoMock.Setup(r => r.GetByIdAsync(6)).ReturnsAsync(acc);

        var result = await _sut.Handle(new UpdateFinancialAccountCommand(6, "حساب شبكة", AccountTypeConsts.Credit, 3), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        acc.AccountTypeId.Should().Be(AccountTypeConsts.Credit);
        acc.BaseCurrencyId.Should().Be(3);
        _accountRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}