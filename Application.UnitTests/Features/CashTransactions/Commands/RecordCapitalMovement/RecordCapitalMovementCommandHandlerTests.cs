using Application.Features.CashTransactions.Commands.RecordCapitalMovement;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.CashTransactions.Commands.RecordCapitalMovement;

public class RecordCapitalMovementCommandHandlerTests
{
    private readonly FakeGenericRepository<CashTransaction> _cashRepo;
    private readonly FakeGenericRepository<Currency> _currencyRepo;
    private readonly FakeGenericRepository<Period> _periodRepo;
    private readonly FakeFinancialAccountRepository _accountRepo;
    private readonly Mock<IPaymentMethodCacheService> _methodCacheMock;
    private readonly Mock<IExchangeRateCacheService> _exchangeRateCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;


    private readonly RecordCapitalMovementCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 27, 20, 0, 0);
    private const int DefaultUserId = 7;

    public RecordCapitalMovementCommandHandlerTests()
    {
        _cashRepo = new FakeGenericRepository<CashTransaction>();
        _currencyRepo = new FakeGenericRepository<Currency>(
            new Currency { CurrencyId = CurrencyConsts.YER, IsBase = true, IsActive = true },
            new Currency { CurrencyId = 3, IsBase = false, IsActive = true });
        _periodRepo = new FakeGenericRepository<Period>(
            new Period { PeriodId = 5, IsActive = true, IsClosed = false });
        _accountRepo = new FakeFinancialAccountRepository(
             new FinancialAccount { AccountId = SystemAccountConsts.MainCashAccountId, AccountName = "الصندوق الرئيسي", AccountTypeId = AccountTypeConsts.Cash, BaseCurrencyId = CurrencyConsts.YER, IsActive = true },
             new FinancialAccount { AccountId = 3, AccountName = "الخزينة", AccountTypeId = AccountTypeConsts.Cash, BaseCurrencyId = CurrencyConsts.YER, IsActive = true },
             new FinancialAccount { AccountId = 4, AccountName = "البنك", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = CurrencyConsts.YER, IsActive = true })
        {
            Balances = new Dictionary<int, decimal> { [1] = 0m, [3] = 50_000m, [4] = 200_000m }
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

        _sut = new RecordCapitalMovementCommandHandler(
            _cashRepo, _currencyRepo, _periodRepo, _accountRepo,
            _methodCacheMock.Object, _exchangeRateCacheMock.Object,
            _dateTimeMock.Object, _userMock.Object,_unitOfWorkMock.Object);
    }

    // يفحص رفض الحركة برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Fact]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new RecordCapitalMovementCommand(3, 1, 1, 10_000m, 1m, true, null, Notes: "إيداع"), CancellationToken.None)).StatusCode.Should().Be(401);
    }

    // يفحص رفض الحركة عند عدم توافق الحساب مع طريقة الدفع أو تكرار المرجع أو الصندوق الرئيسي بدون وردية مفتوحة
    [Fact]
    public async Task Handle_WhenRoutingIncompatibleOrDuplicateRefOrMainDrawerWithoutPeriod_ShouldReturn400Failure()
    {
        // عدم توافق: تحويل بنكي على خزينة نقدية
        var badRoute = new RecordCapitalMovementCommand(3, PaymentMethodConsts.BankTransfer, 1, 10_000m, 1m, true, null, "TR-1", "إيداع");
        (await _sut.Handle(badRoute, CancellationToken.None)).ErrorMessage.Should().Contain("لا يتوافق محاسبياً");

        // الصندوق الرئيسي بدون وردية
        var mainNoPeriod = new RecordCapitalMovementCommand(1, PaymentMethodConsts.Cash, 1, 10_000m, 1m, true, null, Notes: "إيداع");
        (await _sut.Handle(mainNoPeriod, CancellationToken.None)).ErrorMessage.Should().Contain("وردية مفتوحة");

        // مرجع مكرر
        _cashRepo.SetData(new CashTransaction { MethodId = PaymentMethodConsts.BankTransfer, AccountId = 4, ReferenceNumber = "TR-88", IsActive = true });
        var dupRef = new RecordCapitalMovementCommand(4, PaymentMethodConsts.BankTransfer, 1, 10_000m, 1m, true, null, "  TR-88  ", "إيداع");
        (await _sut.Handle(dupRef, CancellationToken.None)).ErrorMessage.Should().Contain("مستخدم مسبقاً");
    }

    // يفحص نجاح إيداع رأس مال (IsDeposit = true) حتى لو كان رصيد الحساب الحالي صفراً مع تحويل العملة الأجنبية (سعودي × 140)
    [Fact]
    public async Task Handle_WhenCapitalDepositToZeroBalanceAccount_ShouldSucceedWithInAndIsIncomeTrue()
    {
        _cashRepo.OnAdd = tx => tx.TransactionId = 601;

        var cmd = new RecordCapitalMovementCommand(
            AccountId: 1, // رصيده الحالي 0 -> لا يمنع الإيداع!
            MethodId: PaymentMethodConsts.Cash,
            CurrencyId: 3, // سعودي
            OriginalAmount: 500m,
            ExchangeRate: null, // يقرأ 140 -> 70,000 يمني
            IsDeposit: true,
            PeriodId: 5,
            Notes: "  تمويل بداية الموسم  ");

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(601);

        _cashRepo.AddedItems.Should().ContainSingle();
        var tx = _cashRepo.AddedItems[0];
        tx.TransactionType.Should().Be(TransactionTypes.Capital);
        tx.CashFlowDirection.Should().Be(CashFlowDirections.In);
        tx.IsIncome.Should().BeTrue();
        tx.AmountYer.Should().Be(70_000m);
        tx.Notes.Should().Be("تمويل بداية الموسم");
        _cashRepo.SaveChangesCallCount.Should().Be(1);
    }

    // يفحص رفض السحب الشخصي (IsDeposit = false) عند عدم كفاية رصيد الحساب، ونجاحه بحركة OUT و IsIncome = false عند توفر الرصيد
    [Fact]
    public async Task Handle_WhenOwnerWithdrawal_ShouldValidateBalanceAndRecordOutTransaction()
    {
        // رصيد الخزينة 50,000 -> محاولة سحب 60,000 تفشل
        var tooMuch = new RecordCapitalMovementCommand(3, PaymentMethodConsts.Cash, 1, 60_000m, 1m, IsDeposit: false, PeriodId: null, Notes: "مسحوبات مالك");
        var failRes = await _sut.Handle(tooMuch, CancellationToken.None);
        failRes.IsSuccess.Should().BeFalse();
        failRes.ErrorMessage.Should().Contain("لا يكفي لسحب");
        _cashRepo.SaveChangesCallCount.Should().Be(0);

        // محاولة سحب 30,000 تنجح
        var validWithdrawal = tooMuch with { OriginalAmount = 30_000m };
        var okRes = await _sut.Handle(validWithdrawal, CancellationToken.None);
        okRes.IsSuccess.Should().BeTrue();
        okRes.StatusCode.Should().Be(201);

        _cashRepo.AddedItems.Should().ContainSingle();
        _cashRepo.AddedItems[0].CashFlowDirection.Should().Be(CashFlowDirections.Out);
        _cashRepo.AddedItems[0].IsIncome.Should().BeFalse();
        _cashRepo.AddedItems[0].AmountYer.Should().Be(30_000m);
    }
}