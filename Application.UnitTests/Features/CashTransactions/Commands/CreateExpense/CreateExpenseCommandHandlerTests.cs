using Application.Features.CashTransactions.Commands.CreateExpense;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.CashTransactions.Commands.CreateExpense;

public class CreateExpenseCommandHandlerTests
{
    private readonly FakeGenericRepository<CashTransaction> _cashRepo;
    private readonly FakeGenericRepository<ExpenseCategory> _expenseCatRepo;
    private readonly FakeGenericRepository<Currency> _currencyRepo;
    private readonly FakeGenericRepository<Period> _periodRepo;
    private readonly FakeFinancialAccountRepository _accountRepo;
    private readonly Mock<IPaymentMethodCacheService> _methodCacheMock;
    private readonly Mock<IExchangeRateCacheService> _exchangeRateCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;


    private readonly CreateExpenseCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 27, 17, 0, 0);
    private const int DefaultUserId = 7;

    public CreateExpenseCommandHandlerTests()
    {
        _cashRepo = new FakeGenericRepository<CashTransaction>();
        _expenseCatRepo = new FakeGenericRepository<ExpenseCategory>(
            new ExpenseCategory { ExpenseCategoryId = 1, Name = "كهرباء ومياه", IsActive = true });
        _currencyRepo = new FakeGenericRepository<Currency>(
            new Currency { CurrencyId = CurrencyConsts.YER, IsBase = true, IsActive = true },
            new Currency { CurrencyId = 3, IsBase = false, IsActive = true });
        _periodRepo = new FakeGenericRepository<Period>(
            new Period { PeriodId = 5, IsActive = true, IsClosed = false, OpenedByUserId = DefaultUserId });
        _accountRepo = new FakeFinancialAccountRepository(
             new FinancialAccount { AccountId = SystemAccountConsts.MainCashAccountId, AccountName = "الصندوق الرئيسي", AccountTypeId = AccountTypeConsts.Cash, BaseCurrencyId = CurrencyConsts.YER, IsActive = true },
             new FinancialAccount { AccountId = 3, AccountName = "الخزينة", AccountTypeId = AccountTypeConsts.Cash, BaseCurrencyId = CurrencyConsts.YER, IsActive = true },
             new FinancialAccount { AccountId = 4, AccountName = "بنك الكريمي يمني", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = CurrencyConsts.YER, IsActive = true },
             new FinancialAccount { AccountId = 5, AccountName = "بنك الكريمي سعودي", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = 3, IsActive = true })
        {
            Balances = new Dictionary<int, decimal> { [1] = 50_000m, [3] = 200_000m, [4] = 500_000m, [5] = 500_000m }
        };
      

        _methodCacheMock = new Mock<IPaymentMethodCacheService>();
        _exchangeRateCacheMock = new Mock<IExchangeRateCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();


        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);
        _exchangeRateCacheMock.Setup(c => c.GetActiveRatesAsync()).ReturnsAsync(new Dictionary<int, decimal> { [3] = 140m });
        _methodCacheMock.Setup(c => c.GetActivePaymentMethodsAsync()).ReturnsAsync(new Dictionary<int, PaymentMethodCacheItem>
        {
            [PaymentMethodConsts.Cash] = new(false, "كاش"),
            [PaymentMethodConsts.BankTransfer] = new(true, "تحويل بنكي")
        });

        _sut = new CreateExpenseCommandHandler(
            _cashRepo, _expenseCatRepo, _currencyRepo, _periodRepo, _accountRepo,
            _methodCacheMock.Object, _exchangeRateCacheMock.Object, _dateTimeMock.Object, _userMock.Object,_unitOfWorkMock.Object);
    }

    // يفحص رفض المصروف برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Fact]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(CreateValidCommand(), CancellationToken.None)).StatusCode.Should().Be(401);
    }

    // يفحص رفض المصروف عند تعطيل فئة المصروف أو عدم توافق الحساب مع طريقة الدفع (اختبار للإصلاح #1)
    [Fact]
    public async Task Handle_WhenExpenseCategoryInactiveOrAccountIncompatibleWithMethod_ShouldReturn400Failure()
    {
        // 1) تحويل بنكي من خزينة كاش (AccountId = 3)
        var incompatibleCmd = CreateValidCommand() with { MethodId = PaymentMethodConsts.BankTransfer, AccountId = 3, ReferenceNumber = "TR-1" };
        (await _sut.Handle(incompatibleCmd, CancellationToken.None)).ErrorMessage.Should().Contain("لا يتوافق محاسبياً");

        // 2) فئة مصروف معطلة
        _expenseCatRepo.SetData(new ExpenseCategory { ExpenseCategoryId = 1, Name = "كهرباء", IsActive = false });
        (await _sut.Handle(CreateValidCommand(), CancellationToken.None)).ErrorMessage.Should().Contain("فئة المصروف");
    }

    // يفحص قاعدة الصندوق الرئيسي رقم 1: اشتراط وردية مفتوحة ومملوكة للمستخدم، ومنع تمرير PeriodId = 0
    [Fact]
    public async Task Handle_WhenMainCashPeriodRulesViolatedOrPeriodIdIsZero_ShouldReturn400Failure()
    {
        // PeriodId = 0 مع الخزينة -> 400
        (await _sut.Handle(CreateValidCommand() with { PeriodId = 0 }, CancellationToken.None)).StatusCode.Should().Be(400);

        // الصندوق الرئيسي رقم 1 بدون وردية -> 400
        var mainNoPeriod = CreateValidCommand() with { AccountId = SystemAccountConsts.MainCashAccountId, PeriodId = null };
        (await _sut.Handle(mainNoPeriod, CancellationToken.None)).ErrorMessage.Should().Contain("وردية مفتوحة");

        // الصندوق الرئيسي على وردية كاشير آخر -> 400
        _periodRepo.SetData(new Period { PeriodId = 5, IsActive = true, IsClosed = false, OpenedByUserId = 99 });
        var mainOtherCashier = mainNoPeriod with { PeriodId = 5 };
        (await _sut.Handle(mainOtherCashier, CancellationToken.None)).ErrorMessage.Should().Contain("كاشيراً آخر");
    }

    // يفحص رفض المصروف إذا كان رصيد الحساب المالي باليمني لا يكفي لتغطية قيمة المصروف
    [Fact]
    public async Task Handle_WhenAccountBalanceIsInsufficient_ShouldReturn400WithoutSaving()
    {
        _accountRepo.Balances[3] = 2_000m; // المطلوب 5,000

        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("لا يكفي لصرف");
        _cashRepo.SaveChangesCallCount.Should().Be(0);
    }

    // يفحص المسار السعيد لمصروف بعملة أجنبية (سعودي × 140 من الكاش) عبر البنك مع PeriodId = null وتعبئة الملاحظة الافتراضية
    [Fact]
    public async Task Handle_WhenForeignCurrencyBankExpenseWithNullPeriod_ShouldConvertSaveAndReturn201()
    {
        _cashRepo.OnAdd = tx => tx.TransactionId = 404;

        var cmd = new CreateExpenseCommand(
            ExpenseCategoryId: 1,
            AccountId: 5,
            MethodId: PaymentMethodConsts.BankTransfer,
            CurrencyId: 3, // سعودي
            OriginalAmount: 100m,
            ExchangeRate: null, // يقرأ 140 من الكاش -> 14,000 يمني
            PeriodId: null,
            ReferenceNumber: "  TR-EXP-1  ",
            Notes: null);

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(404);

        _cashRepo.AddedItems.Should().ContainSingle();
        var tx = _cashRepo.AddedItems[0];
        tx.TransactionType.Should().Be(TransactionTypes.Expense);
        tx.CashFlowDirection.Should().Be(CashFlowDirections.Out);
        tx.IsIncome.Should().BeFalse();
        tx.OriginalAmount.Should().Be(100m);
        tx.ExchangeRateUsed.Should().Be(140m);
        tx.AmountYer.Should().Be(14_000m);
        tx.ReferenceNumber.Should().Be("TR-EXP-1");
        tx.Notes.Should().Be("مصروف: كهرباء ومياه");
        tx.PeriodId.Should().BeNull();
        _cashRepo.SaveChangesCallCount.Should().Be(1);
    }

    private static CreateExpenseCommand CreateValidCommand() =>
        new(
            ExpenseCategoryId: 1,
            AccountId: 3,
            MethodId: PaymentMethodConsts.Cash,
            CurrencyId: CurrencyConsts.YER,
            OriginalAmount: 5_000m,
            ExchangeRate: 1m,
            PeriodId: null);
}