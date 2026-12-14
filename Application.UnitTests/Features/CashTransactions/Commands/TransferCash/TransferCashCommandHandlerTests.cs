using Application.Features.CashTransactions.Commands.TransferCash;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.CashTransactions.Commands.TransferCash;

public class TransferCashCommandHandlerTests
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

    private readonly TransferCashCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 27, 19, 0, 0);
    private const int DefaultUserId = 7;

    public TransferCashCommandHandlerTests()
    {
        _cashRepo = new FakeGenericRepository<CashTransaction>();
        _currencyRepo = new FakeGenericRepository<Currency>(
            new Currency { CurrencyId = CurrencyConsts.YER, IsBase = true, IsActive = true },
            new Currency { CurrencyId = 3, IsBase = false, IsActive = true });
        _periodRepo = new FakeGenericRepository<Period>(
            new Period { PeriodId = 5, IsActive = true, IsClosed = false });

        _accountRepo = new FakeFinancialAccountRepository(
              new FinancialAccount { AccountId = SystemAccountConsts.MainCashAccountId, AccountName = "الصندوق الرئيسي", BaseCurrencyId = CurrencyConsts.YER, IsActive = true },
              new FinancialAccount { AccountId = 3, AccountName = "الخزينة", BaseCurrencyId = CurrencyConsts.YER, IsActive = true },
              new FinancialAccount { AccountId = 4, AccountName = "بنك الكريمي", BaseCurrencyId = CurrencyConsts.YER, IsActive = true },
              new FinancialAccount { AccountId = 5, AccountName = "خزينة سعودي", BaseCurrencyId = 3, IsActive = true },
              new FinancialAccount { AccountId = 6, AccountName = "بنك سعودي", BaseCurrencyId = 3, IsActive = true })
        {
            Balances = new Dictionary<int, decimal> { [1] = 100_000m, [3] = 500_000m, [4] = 1_000_000m, [5] = 500_000m, [6] = 1_000_000m }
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

        _sut = new TransferCashCommandHandler(
            _cashRepo, _currencyRepo, _periodRepo, _accountRepo,
            _methodCacheMock.Object, _exchangeRateCacheMock.Object,
            _dateTimeMock.Object, _userMock.Object, _unitOfWorkMock.Object);
    }

    // يفحص رفض التحويل برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Fact]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new TransferCashCommand(3, 4, 1, 1, 10_000m, 1m, null), CancellationToken.None)).StatusCode.Should().Be(401);
    }

    // يفحص رفض التحويل لنفس الحساب أو عند تعطيل أحد الحسابين أو تكرار رقم المرجع
    [Fact]
    public async Task Handle_WhenSameAccountOrInactiveAccountOrDuplicateReference_ShouldReturn400Failure()
    {
        // نفس الحساب
        (await _sut.Handle(new TransferCashCommand(3, 3, 1, 1, 10_000m, 1m, null), CancellationToken.None)).StatusCode.Should().Be(400);

        // حساب معطل
        _accountRepo.SetData(
            new FinancialAccount { AccountId = 3, AccountName = "الخزينة", IsActive = true, BaseCurrencyId = CurrencyConsts.YER },
            new FinancialAccount { AccountId = 4, AccountName = "البنك", IsActive = false, BaseCurrencyId = CurrencyConsts.YER });
        (await _sut.Handle(new TransferCashCommand(3, 4, 1, 1, 10_000m, 1m, null), CancellationToken.None)).StatusCode.Should().Be(400);

        // مرجع مكرر
        _accountRepo.SetData(
            new FinancialAccount { AccountId = 3, AccountName = "الخزينة", BaseCurrencyId = CurrencyConsts.YER, IsActive = true },
            new FinancialAccount { AccountId = 4, AccountName = "البنك", BaseCurrencyId = CurrencyConsts.YER, IsActive = true });
        _cashRepo.SetData(new CashTransaction { MethodId = PaymentMethodConsts.BankTransfer, AccountId = 4, ReferenceNumber = "TR-55", IsActive = true });
        var dupRes = await _sut.Handle(new TransferCashCommand(3, 4, PaymentMethodConsts.BankTransfer, 1, 10_000m, 1m, null, "  TR-55  "), CancellationToken.None);
        dupRes.ErrorMessage.Should().Contain("مستخدم مسبقاً");
    }

    // يفحص اشتراط وجود وردية مفتوحة لأي تحويل يمس الصندوق الرئيسي (سواء كان المرسل 1 أو المستلم 1)
    [Theory]
    [InlineData(1, 3)] // من الصندوق الرئيسي للخزينة
    [InlineData(3, 1)] // من الخزينة للصندوق الرئيسي
    public async Task Handle_WhenMainCashDrawerInvolvedWithoutOpenPeriod_ShouldReturn400Failure(int fromId, int toId)
    {
        var result = await _sut.Handle(new TransferCashCommand(fromId, toId, PaymentMethodConsts.Cash, 1, 5_000m, 1m, PeriodId: null), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("وردية مفتوحة");
    }

    // يفحص رفض التحويل إذا كان رصيد الحساب المرسِل لا يكفي باليمني دون فتح الترانزاكشن
    [Fact]
    public async Task Handle_WhenFromAccountBalanceIsInsufficient_ShouldReturn400WithoutOpeningTransaction()
    {
        _accountRepo.Balances[3] = 5_000m; // المطلوب 10,000

        var result = await _sut.Handle(new TransferCashCommand(3, 4, PaymentMethodConsts.Cash, 1, 10_000m, 1m, null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("لا يكفي لتحويل");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص المسار السعيد لتحويل بعملة أجنبية (سعودي × 140) من الخزينة للبنك مع PeriodId = null: إنشاء قيد مزدوج (OUT + IN) بنفس TransferGroupId واعتماد Commit برمز 201
    [Fact]
    public async Task Handle_WhenValidForeignCurrencyTransfer_ShouldCreateMatchingOutAndInLegsAndCommit201()
    {
        var cmd = new TransferCashCommand(
            FromAccountId: 5,
            ToAccountId: 6,
            MethodId: PaymentMethodConsts.Cash,
            CurrencyId: 3, // سعودي
            OriginalAmount: 100m,
            ExchangeRate: null, // يقرأ 140 -> 14,000 يمني
            PeriodId: null,
            ReferenceNumber: null,
            Notes: null);

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().NotBe(Guid.Empty);

        _cashRepo.AddedItems.Should().HaveCount(2);

        var legOut = _cashRepo.AddedItems[0];
        legOut.TransferGroupId.Should().Be(result.Data);
        legOut.AccountId.Should().Be(5);
        legOut.TransactionType.Should().Be(TransactionTypes.Transfer);
        legOut.CashFlowDirection.Should().Be(CashFlowDirections.Out);
        legOut.IsIncome.Should().BeFalse();
        legOut.OriginalAmount.Should().Be(100m);
        legOut.ExchangeRateUsed.Should().Be(140m);
        legOut.AmountYer.Should().Be(14_000m);

        var legIn = _cashRepo.AddedItems[1];
        legIn.TransferGroupId.Should().Be(result.Data);
        legIn.AccountId.Should().Be(6);
        legIn.TransactionType.Should().Be(TransactionTypes.Transfer);
        legIn.CashFlowDirection.Should().Be(CashFlowDirections.In);
        legIn.IsIncome.Should().BeTrue();
        legIn.OriginalAmount.Should().Be(100m);
        legIn.AmountYer.Should().Be(14_000m);

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص عمل Rollback وإرجاع خطأ 500 عند حدوث استثناء مفاجئ أثناء الحفظ
    [Fact]
    public async Task Handle_WhenExceptionOccursInsideTransaction_ShouldRollbackAndReturn500()
    {
        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("DB Failure"));

        var result = await _sut.Handle(new TransferCashCommand(3, 4, PaymentMethodConsts.Cash, 1, 5_000m, 1m, null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(500);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }
}