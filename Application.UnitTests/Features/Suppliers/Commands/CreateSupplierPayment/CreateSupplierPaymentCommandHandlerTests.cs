using Application.Features.Suppliers.Commands.CreateSupplierPayment;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Constants;
using Domain.Entities;
using Domain.Entities_Views;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Suppliers.Commands.CreateSupplierPayment;

public class CreateSupplierPaymentCommandHandlerTests
{
    private readonly FakeGenericRepository<Supplier> _supplierRepo;
    private readonly FakeGenericRepository<Currency> _currencyRepo;
    private readonly FakeGenericRepository<Period> _periodRepo;
    private readonly FakeGenericRepository<OpeningBalance> _openingBalanceRepo;
    private readonly FakeGenericRepository<PurchaseInvoice> _invoiceRepo;
    private readonly FakeGenericRepository<PaymentBatch> _batchRepo;
    private readonly FakeGenericRepository<CashTransaction> _cashRepo;
    private readonly FakeGenericRepository<PaymentAllocation> _allocationRepo;
    private readonly FakeGenericRepository<ViewSupplierOutstandingInvoice> _outstandingViewRepo;
    private readonly FakeFinancialAccountRepository _financialAccountRepo;

    private readonly Mock<IPaymentMethodCacheService> _paymentMethodCacheMock;
    private readonly Mock<IExchangeRateCacheService> _exchangeRateCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;

    private readonly CreateSupplierPaymentCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 21, 0, 0);
    private const int DefaultUserId = 7;
    private const int DefaultSupplierId = 10;

    public CreateSupplierPaymentCommandHandlerTests()
    {
        _supplierRepo = new FakeGenericRepository<Supplier>(
            new Supplier { SupplierId = DefaultSupplierId, Name = "مورد الألبان", IsActive = true });

        _currencyRepo = new FakeGenericRepository<Currency>(
            new Currency { CurrencyId = CurrencyConsts.YER, CurrencyCode = "YER", IsBase = true, IsActive = true },
            new Currency { CurrencyId = 3, CurrencyCode = "SAR", IsBase = false, IsActive = true });

        _periodRepo = new FakeGenericRepository<Period>(
            new Period { PeriodId = 5, IsActive = true, IsClosed = false, OpenedByUserId = DefaultUserId });

        _openingBalanceRepo = new FakeGenericRepository<OpeningBalance>();
        _invoiceRepo = new FakeGenericRepository<PurchaseInvoice>();
        _batchRepo = new FakeGenericRepository<PaymentBatch>();
        _cashRepo = new FakeGenericRepository<CashTransaction>();
        _allocationRepo = new FakeGenericRepository<PaymentAllocation>();
        _outstandingViewRepo = new FakeGenericRepository<ViewSupplierOutstandingInvoice>();

        _financialAccountRepo = new FakeFinancialAccountRepository(
            new FinancialAccount { AccountId = SystemAccountConsts.MainCashAccountId, AccountTypeId = AccountTypeConsts.Cash, BaseCurrencyId = CurrencyConsts.YER, IsActive = true },
            new FinancialAccount { AccountId = 3, AccountTypeId = AccountTypeConsts.Cash, BaseCurrencyId = CurrencyConsts.YER, IsActive = true },
            new FinancialAccount { AccountId = 4, AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = CurrencyConsts.YER, IsActive = true },
            new FinancialAccount { AccountId = 5, AccountTypeId = AccountTypeConsts.Cash, BaseCurrencyId = 3, IsActive = true },
            new FinancialAccount { AccountId = 6, AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = 3, IsActive = true })
        {
            Balances = new Dictionary<int, decimal>
            {
                [SystemAccountConsts.MainCashAccountId] = 200_000m,
                [3] = 500_000m,
                [4] = 1_000_000m,
                [5] = 500_000m,
                [6] = 1_000_000m
            }
        };

        _paymentMethodCacheMock = new Mock<IPaymentMethodCacheService>();
        _exchangeRateCacheMock = new Mock<IExchangeRateCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);
        _exchangeRateCacheMock.Setup(c => c.GetActiveRatesAsync()).ReturnsAsync(new Dictionary<int, decimal> { [3] = 140m });
        _paymentMethodCacheMock.Setup(c => c.GetActivePaymentMethodsAsync()).ReturnsAsync(new Dictionary<int, PaymentMethodCacheItem>
        {
            [PaymentMethodConsts.Cash] = new(false, "كاش"),
            [PaymentMethodConsts.BankTransfer] = new(true, "تحويل بنكي"),
            [PaymentMethodConsts.CreditCard] = new(true, "بطاقة شبكة")
        });

        _sut = new CreateSupplierPaymentCommandHandler(
            _supplierRepo,
            _currencyRepo,
            _periodRepo,
            _openingBalanceRepo,
            _invoiceRepo,
            _batchRepo,
            _cashRepo,
            _allocationRepo,
            _outstandingViewRepo,
            _financialAccountRepo,
            _paymentMethodCacheMock.Object,
            _exchangeRateCacheMock.Object,
            _dateTimeMock.Object,
            _userMock.Object,
            _unitOfWorkMock.Object);
    }

    // يفحص رفض السند برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure(int userId)
    {
        _userMock.Setup(u => u.UserId).Returns(userId);
        (await _sut.Handle(CreateValidCommand(), CancellationToken.None)).StatusCode.Should().Be(401);
    }

    // يفحص رفض التكرار برمز 409 إذا كان IdempotencyKey مستخدماً مسبقاً دون فتح ترانزاكشن
    [Fact]
    public async Task Handle_WhenIdempotencyKeyAlreadyExists_ShouldReturn409WithoutOpeningTransaction()
    {
        var cmd = CreateValidCommand();
        _batchRepo.SetData(new PaymentBatch { PaymentBatchID = 777, IdempotencyKey = cmd.IdempotencyKey });

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("777");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص إرجاع 404 إذا لم يوجد المورد، و400 عند الصرف من الصندوق الرئيسي رقم 1 بدون وردية، و403 على وردية كاشير آخر
    [Fact]
    public async Task Handle_WhenSupplierMissingOrMainDrawerPeriodRulesViolated_ShouldReturnAppropriateFailure()
    {
        _supplierRepo.SetData();
        (await _sut.Handle(CreateValidCommand(), CancellationToken.None)).StatusCode.Should().Be(404);

        _supplierRepo.SetData(new Supplier { SupplierId = DefaultSupplierId, Name = "مورد", IsActive = true });
        var noPeriodCmd = CreateValidCommand() with
        {
            PeriodId = null,
            Payments = new[] { new SupplierPaymentLineDto(PaymentMethodConsts.Cash, SystemAccountConsts.MainCashAccountId, 500m) }
        };
        (await _sut.Handle(noPeriodCmd, CancellationToken.None)).StatusCode.Should().Be(400);

        _periodRepo.SetData(new Period { PeriodId = 5, IsActive = true, IsClosed = false, OpenedByUserId = 99 });
        var otherCashierCmd = noPeriodCmd with { PeriodId = 5 };
        (await _sut.Handle(otherCashierCmd, CancellationToken.None)).StatusCode.Should().Be(403);
    }

    // يفحص رفض السداد إذا كان نوع الحساب المالي لا يتوافق محاسبياً مع طريقة الدفع
    [Fact]
    public async Task Handle_WhenAccountIsIncompatibleWithPaymentMethod_ShouldReturn400WithoutOpeningTransaction()
    {
        var cmd = CreateValidCommand() with
        {
            Payments = new[] { new SupplierPaymentLineDto(PaymentMethodConsts.BankTransfer, 3, 500m, "TR-1") }
        };

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("لا يتوافق محاسبياً");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص التراجع والرفض عند عدم كفاية رصيد الحساب المالي أو تجاوز المبلغ المدفوع لإجمالي مستحقات المورد
    [Fact]
    public async Task Handle_WhenAccountBalanceInsufficientOrPaymentExceedsTotalDebt_ShouldRollbackAndReturn400()
    {
        _financialAccountRepo.Balances = new Dictionary<int, decimal> { [4] = 100m };
        var lowBalResult = await _sut.Handle(CreateValidCommand(), CancellationToken.None);
        lowBalResult.StatusCode.Should().Be(400);
        lowBalResult.ErrorMessage.Should().Contain("لا يكفي لصرف");

        _financialAccountRepo.Balances = new Dictionary<int, decimal> { [4] = 100_000m };
        _outstandingViewRepo.SetData(new ViewSupplierOutstandingInvoice
        {
            SupplierID = DefaultSupplierId,
            CurrencyID = CurrencyConsts.YER,
            InvoiceID = 1,
            InvoiceDate = _fixedNow.AddDays(-2),
            RemainingDebtAmount = 500m
        });

        var overpayResult = await _sut.Handle(CreateValidCommand(), CancellationToken.None);
        overpayResult.StatusCode.Should().Be(400);
        overpayResult.ErrorMessage.Should().Contain("يتجاوز إجمالي المستحقات");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    // يفحص خوارزمية FIFO الكاملة بعملة أجنبية (سعودي × 140) ودفعتين: تسدد الافتتاحي أولاً ثم الفاتورة الأقدم بالكامل (Paid) ثم الأحدث جزئياً (Partial)
    [Fact]
    public async Task Handle_WhenFifoModeWithOpeningBalanceAndTwoPaymentsInForeignCurrency_ShouldAllocateInExactFifoOrder()
    {
        const int sarCurrencyId = 3;
        _openingBalanceRepo.SetData(new OpeningBalance { BalanceId = 50, SupplierId = DefaultSupplierId, CurrencyId = sarCurrencyId, Amount = 500m, IsActive = true });
        _allocationRepo.SetData(new PaymentAllocation
        {
            OpeningBalanceID = 50,
            AllocatedAmount = 200m,
            IsActive = true,
            CashTransaction = new CashTransaction { IsActive = true, IsIncome = false, CashFlowDirection = CashFlowDirections.Out },
            PaymentBatch = new PaymentBatch { IsActive = true }
        });

        _outstandingViewRepo.SetData(
            new ViewSupplierOutstandingInvoice { SupplierID = DefaultSupplierId, CurrencyID = sarCurrencyId, InvoiceID = 2, InvoiceDate = _fixedNow.AddDays(-1), RemainingDebtAmount = 400m },
            new ViewSupplierOutstandingInvoice { SupplierID = DefaultSupplierId, CurrencyID = sarCurrencyId, InvoiceID = 1, InvoiceDate = _fixedNow.AddDays(-5), RemainingDebtAmount = 500m });

        var inv1 = new PurchaseInvoice { InvoiceId = 1, PaymentStatusId = PaymentStatusConsts.Credit };
        var inv2 = new PurchaseInvoice { InvoiceId = 2, PaymentStatusId = PaymentStatusConsts.Credit };
        _invoiceRepo.SetData(inv1, inv2);
        _batchRepo.OnAdd = b => b.PaymentBatchID = 800;

        var command = new CreateSupplierPaymentCommand(
            IdempotencyKey: Guid.NewGuid(),
            PeriodId: null,
            SupplierId: DefaultSupplierId,
            CurrencyId: sarCurrencyId,
            ExchangeRate: null,
            Notes: "سداد شامل FIFO",
            Payments: new[]
            {
                new SupplierPaymentLineDto(PaymentMethodConsts.Cash, 5, 450m),
                new SupplierPaymentLineDto(PaymentMethodConsts.BankTransfer, 6, 550m, "TR-FIFO")
            });

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data!.PaymentBatchId.Should().Be(800);
        result.Data.CurrencyCode.Should().Be("SAR");
        result.Data.TotalPaidAmount.Should().Be(1_000m);
        result.Data.TotalPaidAmountYER.Should().Be(140_000m);
        result.Data.AllocatedToOpeningBalance.Should().Be(300m);
        result.Data.AllocatedToInvoices.Should().Be(700m);
        result.Data.PaidInvoicesCount.Should().Be(2);

        inv1.PaymentStatusId.Should().Be(PaymentStatusConsts.Paid);
        inv2.PaymentStatusId.Should().Be(PaymentStatusConsts.Partial);

        _cashRepo.AddedItems.Should().HaveCount(2);
        _allocationRepo.AddedItems.Should().HaveCount(4);
        _allocationRepo.AddedItems[0].OpeningBalanceID.Should().Be(50);
        _allocationRepo.AddedItems[0].AllocatedAmount.Should().Be(300m);
        _allocationRepo.AddedItems[1].PurchaseInvoiceID.Should().Be(1);
        _allocationRepo.AddedItems[1].AllocatedAmount.Should().Be(150m);
        _allocationRepo.AddedItems[2].PurchaseInvoiceID.Should().Be(1);
        _allocationRepo.AddedItems[2].AllocatedAmount.Should().Be(350m);
        _allocationRepo.AddedItems[3].PurchaseInvoiceID.Should().Be(2);
        _allocationRepo.AddedItems[3].AllocatedAmount.Should().Be(200m);

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص وضع سداد فواتير محددة (SpecificInvoiceIdsToPay): يتجاهل الرصيد الافتتاحي والفواتير الأخرى ويسدد الفاتورة المحددة فقط
    [Fact]
    public async Task Handle_WhenSpecificInvoiceIdsProvided_ShouldSkipOpeningBalanceAndPayOnlySpecifiedInvoice()
    {
        _openingBalanceRepo.SetData(new OpeningBalance { BalanceId = 50, SupplierId = DefaultSupplierId, CurrencyId = CurrencyConsts.YER, Amount = 500m, IsActive = true });
        _outstandingViewRepo.SetData(
            new ViewSupplierOutstandingInvoice { SupplierID = DefaultSupplierId, CurrencyID = CurrencyConsts.YER, InvoiceID = 1, InvoiceDate = _fixedNow.AddDays(-5), RemainingDebtAmount = 500m },
            new ViewSupplierOutstandingInvoice { SupplierID = DefaultSupplierId, CurrencyID = CurrencyConsts.YER, InvoiceID = 2, InvoiceDate = _fixedNow.AddDays(-1), RemainingDebtAmount = 400m });

        var inv2 = new PurchaseInvoice { InvoiceId = 2, PaymentStatusId = PaymentStatusConsts.Credit };
        _invoiceRepo.SetData(inv2);

        var command = CreateValidCommand() with
        {
            Payments = new[] { new SupplierPaymentLineDto(PaymentMethodConsts.BankTransfer, 4, 400m, "TR-SPEC") },
            SpecificInvoiceIdsToPay = new[] { 2 }
        };

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data!.AllocatedToOpeningBalance.Should().Be(0m);
        result.Data.AllocatedToInvoices.Should().Be(400m);
        result.Data.PaidInvoicesCount.Should().Be(1);
        inv2.PaymentStatusId.Should().Be(PaymentStatusConsts.Paid);
    }

    // يفحص التراجع والرفض إذا احتوت SpecificInvoiceIdsToPay على فاتورة مسددة أو غير تابعة للمورد بهذه العملة
    [Fact]
    public async Task Handle_WhenSpecificInvoiceIsNotUnpaidForSupplierAndCurrency_ShouldRollbackAndReturn400()
    {
        _outstandingViewRepo.SetData(new ViewSupplierOutstandingInvoice { SupplierID = DefaultSupplierId, CurrencyID = CurrencyConsts.YER, InvoiceID = 1, InvoiceDate = _fixedNow, RemainingDebtAmount = 500m });

        var command = CreateValidCommand() with { SpecificInvoiceIdsToPay = new[] { 99 } };

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private static CreateSupplierPaymentCommand CreateValidCommand() =>
        new(
            IdempotencyKey: Guid.NewGuid(),
            PeriodId: null,
            SupplierId: DefaultSupplierId,
            CurrencyId: CurrencyConsts.YER,
            ExchangeRate: 1m,
            Notes: "سداد مورد",
            Payments: new[] { new SupplierPaymentLineDto(PaymentMethodConsts.BankTransfer, 4, 1_000m, "TR-100") });
}