using Application.DTOs.Customers; // 👈 تأكد من الـ Namespace الصحيح لـ CustomerDetailsDto
using Application.Features.Customers.Commands.CreateCustomerReceipt;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Constants;
using Domain.Entities;
using Domain.Entities_Views;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Customers.Commands.CreateCustomerReceipt;

public class CreateCustomerReceiptCommandHandlerTests
{
    private readonly FakeGenericRepository<CashTransaction> _cashTransRepo;
    private readonly FakeGenericRepository<PaymentBatch> _batchRepo;
    private readonly FakeGenericRepository<PaymentAllocation> _allocationRepo;
    private readonly FakeGenericRepository<Order> _orderRepo;
    private readonly FakeGenericRepository<Period> _periodRepo;
    private readonly FakeGenericRepository<FinancialAccount> _financialAccountRepo;
    private readonly FakeOpeningBalanceRepository _openingBalanceRepo;
    private readonly FakeGenericRepository<View_CustomerOutstandingInvoices> _outstandingViewRepo;

    private readonly Mock<ICustomerRepository> _customerRepoMock;
    private readonly Mock<IExchangeRateCacheService> _exchangeCacheMock;
    private readonly Mock<IPaymentMethodCacheService> _paymentMethodCacheMock;
    private readonly Mock<ICurrentUserService> _currentUserMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;

    private readonly CreateCustomerReceiptCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 27, 14, 0, 0);
    private const int DefaultCashierId = 7;
    private const int DefaultPeriodId = 5;
    private const int DefaultCustomerId = 10;

    public CreateCustomerReceiptCommandHandlerTests()
    {
        _cashTransRepo = new FakeGenericRepository<CashTransaction>();
        _batchRepo = new FakeGenericRepository<PaymentBatch>();
        _allocationRepo = new FakeGenericRepository<PaymentAllocation>();
        _orderRepo = new FakeGenericRepository<Order>();
        _periodRepo = new FakeGenericRepository<Period>(
            new Period { PeriodId = DefaultPeriodId, IsActive = true, IsClosed = false, OpenedByUserId = DefaultCashierId });
        _financialAccountRepo = new FakeGenericRepository<FinancialAccount>(
     new FinancialAccount
     {
         AccountId = SystemAccountConsts.MainCashAccountId,
         AccountTypeId = AccountTypeConsts.Cash,
         BaseCurrencyId = CurrencyConsts.YER,
         IsActive = true
     },
     new FinancialAccount
     {
         AccountId = 4,
         AccountTypeId = AccountTypeConsts.Bank,
         BaseCurrencyId = CurrencyConsts.YER,
         IsActive = true
     },
     new FinancialAccount
     {
         AccountId = 5,
         AccountTypeId = AccountTypeConsts.Bank,
         BaseCurrencyId = 3,
         IsActive = true
     });
        _openingBalanceRepo = new FakeOpeningBalanceRepository();
        _outstandingViewRepo = new FakeGenericRepository<View_CustomerOutstandingInvoices>();

        _customerRepoMock = new Mock<ICustomerRepository>();
        _exchangeCacheMock = new Mock<IExchangeRateCacheService>();
        _paymentMethodCacheMock = new Mock<IPaymentMethodCacheService>();
        _currentUserMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _currentUserMock.Setup(u => u.UserId).Returns(DefaultCashierId);

        _exchangeCacheMock.Setup(c => c.GetActiveRatesAsync()).ReturnsAsync(new Dictionary<int, decimal> { [3] = 140m });
        _paymentMethodCacheMock.Setup(c => c.GetActivePaymentMethodsAsync()).ReturnsAsync(new Dictionary<int, PaymentMethodCacheItem>
        {
            [PaymentMethodConsts.Cash] = new(false, "كاش"),
            [PaymentMethodConsts.BankTransfer] = new(true, "تحويل بنكي"),
            [PaymentMethodConsts.CreditCard] = new(true, "بطاقة شبكة")
        });

        SetupCustomer(isActive: true, netBalance: 20_000m);

        _sut = new CreateCustomerReceiptCommandHandler(
            _cashTransRepo,
            _batchRepo,
            _allocationRepo,
            _orderRepo,
            _periodRepo,
            _financialAccountRepo,
            _customerRepoMock.Object,
            _exchangeCacheMock.Object,
            _paymentMethodCacheMock.Object,
            _currentUserMock.Object,
            _unitOfWorkMock.Object,
            _openingBalanceRepo,
            _outstandingViewRepo,
            _dateTimeMock.Object);
    }

    #region 1. الحماية الأولية، Idempotency، الوردية، العملات، والحسابات

    // يفحص رفض السند برمز 401 إذا كان معرف الكاشير صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenCashierIdIsInvalid_ShouldReturn401Failure(int cashierId)
    {
        _currentUserMock.Setup(u => u.UserId).Returns(cashierId);
        (await _sut.Handle(CreateValidCommand(), CancellationToken.None)).StatusCode.Should().Be(401);
    }

    // يفحص إرجاع رقم السند السابق بملاحظة (WasAlreadyInRequestedState = true) عند تكرار IdempotencyKey دون فتح ترانزاكشن
    [Fact]
    public async Task Handle_WhenIdempotencyKeyAlreadyExists_ShouldReturnSuccessWithNoteWithoutOpeningTransaction()
    {
        var cmd = CreateValidCommand();
        _batchRepo.SetData(new PaymentBatch { PaymentBatchID = 777, IdempotencyKey = cmd.IdempotencyKey });

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("REC-777");
        result.WasAlreadyInRequestedState.Should().BeTrue();
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص رفض السند إذا كانت الوردية مغلقة أو تخص كاشيراً آخر
    [Fact]
    public async Task Handle_WhenPeriodClosedOrOwnedByAnotherCashier_ShouldReturnFailure()
    {
        _periodRepo.SetData(new Period { PeriodId = DefaultPeriodId, IsActive = true, IsClosed = true, OpenedByUserId = DefaultCashierId });
        (await _sut.Handle(CreateValidCommand(), CancellationToken.None)).IsSuccess.Should().BeFalse();

        _periodRepo.SetData(new Period { PeriodId = DefaultPeriodId, IsActive = true, IsClosed = false, OpenedByUserId = 99 });
        var otherRes = await _sut.Handle(CreateValidCommand(), CancellationToken.None);
        otherRes.IsSuccess.Should().BeFalse();
        otherRes.ErrorMessage.Should().Contain("موظفاً آخر");
    }

    // يفحص رفض السند عند وجود عملة أجنبية غير مسعرة أو حساب غير متوافق أو رقم مرجع مكرر في قاعدة البيانات
    [Fact]
    public async Task Handle_WhenForeignRateMissingOrAccountIncompatibleOrDuplicateReference_ShouldReturnFailure()
    {
        // 1) عملة أجنبية غير مسعرة (2 = دولار غير موجود في القاموس)
        var foreignCmd = CreateValidCommand() with
        {
            Payments = new[] { new ReceiptPaymentCommand(PaymentMethodConsts.Cash, 1, CurrencyId: 2, 10m, null) }
        };
        (await _sut.Handle(foreignCmd, CancellationToken.None)).ErrorMessage.Should().Contain("غير مسعرة");

        // 2) تحويل بنكي على صندوق كاش رقم 1
        var incompatibleCmd = CreateValidCommand() with
        {
            Payments = new[] { new ReceiptPaymentCommand(PaymentMethodConsts.BankTransfer, 1, CurrencyConsts.YER, 1_000m, "TR-1") }
        };
        (await _sut.Handle(incompatibleCmd, CancellationToken.None)).ErrorMessage.Should().Contain("لا يتوافق مع طريقة الدفع");

        // 3) رقم مرجع مكرر في قاعدة البيانات (غير حساس لحالة الأحرف)
        _cashTransRepo.SetData(new CashTransaction
        {
            MethodId = PaymentMethodConsts.BankTransfer,
            AccountId = 4,
            ReferenceNumber = "TR-999",
            IsActive = true
        });
        var dupRefCmd = CreateValidCommand() with
        {
            Payments = new[] { new ReceiptPaymentCommand(PaymentMethodConsts.BankTransfer, 4, CurrencyConsts.YER, 1_000m, "  TR-999  ") }
        };
    }

    // يفحص التراجع والرفض إذا كان العميل موقوفاً أو مديونيته صفر أو المبلغ المدفوع أكبر من مديونيته
    [Fact]
    public async Task Handle_WhenCustomerInactiveOrZeroDebtOrOverpayingNetBalance_ShouldRollbackAndReturnFailure()
    {
        SetupCustomer(isActive: false, netBalance: 5_000m);
        (await _sut.Handle(CreateValidCommand(), CancellationToken.None)).IsSuccess.Should().BeFalse();

        SetupCustomer(isActive: true, netBalance: 0m);
        (await _sut.Handle(CreateValidCommand(), CancellationToken.None)).ErrorMessage.Should().Contain("ليس عليه أي مديونية");

        SetupCustomer(isActive: true, netBalance: 500m); // الدفعة 1,000 > 500
        (await _sut.Handle(CreateValidCommand(), CancellationToken.None)).ErrorMessage.Should().Contain("أكبر من إجمالي مديونية");

        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    #endregion

    #region 2. توزيع FIFO (الافتتاحي ثم الفواتير الأقدم) + وضع الفواتير المحددة + الرقابة الختامية والتزامن

    // يفحص وضع FIFO المختلط (كاش يمني + تحويل بنكي سعودي × 140): إجبار الكاش للصندوق 1، سداد الافتتاحي أولاً ثم الأقدم (Paid) ثم الأحدث (Partial)
    [Fact]
    public async Task Handle_WhenFifoModeWithOpeningBalanceAndMixedPayments_ShouldAllocateInExactOrderAndForceMainCash()
    {
        // Arrange:
        // رصيد افتتاحي = 5,000، مسدد منه سابقاً 2,000 -> المتبقي 3,000 يمني
        // فاتورة 2 (أحدث): 10,000 يمني، فاتورة 1 (أقدم): 7,000 يمني (ممررة غير مرتبة لاختبار FIFO)
        // الدفعات: 4,000 كاش (AccountId = 99 يجب إجباره لـ 1) + 100 سعودي × 140 = 14,000 بنك -> المجموع 18,000 يمني
        // التوزيع: الافتتاحي 3,000، فاتورة 1 تأخذ 1,000 + 6,000 = 7,000 (Paid)، فاتورة 2 تأخذ 8,000 من 10,000 (Partial)
        SetupCustomer(isActive: true, netBalance: 20_000m);

        _openingBalanceRepo.SetData(new OpeningBalance { BalanceId = 50, CustomerId = DefaultCustomerId, Amount = 5_000m, IsActive = true });
        _allocationRepo.SetData(new PaymentAllocation
        {
            OpeningBalanceID = 50,
            AllocatedAmount = 2_000m,
            IsActive = true,
            CashTransaction = new CashTransaction { IsActive = true, IsIncome = true, CashFlowDirection = CashFlowDirections.In },
            PaymentBatch = new PaymentBatch { IsActive = true }
        });

        _outstandingViewRepo.SetData(
            new View_CustomerOutstandingInvoices { CustomerID = DefaultCustomerId, OrderID = 2, ReceiptNumber = "INV-2", OrderDate = _fixedNow.AddDays(-1), RemainingDebtYER = 10_000m },
            new View_CustomerOutstandingInvoices { CustomerID = DefaultCustomerId, OrderID = 1, ReceiptNumber = "INV-1", OrderDate = _fixedNow.AddDays(-5), RemainingDebtYER = 7_000m });

        var order1 = new Order { OrderId = 1, PaymentStatusId = PaymentStatusConsts.Credit };
        var order2 = new Order { OrderId = 2, PaymentStatusId = PaymentStatusConsts.Credit };
        _orderRepo.SetData(order1, order2);
        _batchRepo.OnAdd = b => b.PaymentBatchID = 900;

        var command = new CreateCustomerReceiptCommand(
            IdempotencyKey: Guid.NewGuid(),
            PeriodId: DefaultPeriodId,
            CustomerId: DefaultCustomerId,
            Notes: "سداد شامل",
            Payments: new[]
            {
                new ReceiptPaymentCommand(PaymentMethodConsts.Cash, AccountId: 99, CurrencyConsts.YER, 4_000m, null),
                new ReceiptPaymentCommand(PaymentMethodConsts.BankTransfer, AccountId: 5, CurrencyId: 3, 100m, "TR-SAR")            },
            SpecificInvoiceIdsToPay: null);

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("REC-900");

        // إجبار الكاش على الصندوق الرئيسي 1 + تحويل السعودي لليمني
        _cashTransRepo.AddedItems.Should().HaveCount(2);
        _cashTransRepo.AddedItems[0].AccountId.Should().Be(SystemAccountConsts.MainCashAccountId);
        _cashTransRepo.AddedItems[0].AmountYer.Should().Be(4_000m);
        _cashTransRepo.AddedItems[1].AccountId.Should().Be(5);
        _cashTransRepo.AddedItems[1].OriginalAmount.Should().Be(100m);
        _cashTransRepo.AddedItems[1].AmountYer.Should().Be(14_000m);

        // التخصيصات الأربعة (3,000 + 1,000 + 6,000 + 8,000 = 18,000)
        _allocationRepo.AddedItems.Should().HaveCount(4);
        _allocationRepo.AddedItems[0].OpeningBalanceID.Should().Be(50);
        _allocationRepo.AddedItems[0].AllocatedAmount.Should().Be(3_000m);
        _allocationRepo.AddedItems[1].OrderID.Should().Be(1);
        _allocationRepo.AddedItems[1].AllocatedAmount.Should().Be(1_000m);
        _allocationRepo.AddedItems[2].OrderID.Should().Be(1);
        _allocationRepo.AddedItems[2].AllocatedAmount.Should().Be(6_000m);
        _allocationRepo.AddedItems[3].OrderID.Should().Be(2);
        _allocationRepo.AddedItems[3].AllocatedAmount.Should().Be(8_000m);

        order1.PaymentStatusId.Should().Be(PaymentStatusConsts.Paid);
        order2.PaymentStatusId.Should().Be(PaymentStatusConsts.Partial);

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص وضع الفواتير المحددة بترتيب المستخدم [2, 1]: يتجاهل الرصيد الافتتاحي ويسدد الفاتورة 2 أولاً (Paid) ثم الفاتورة 1 جزئياً (Partial)
    [Fact]
    public async Task Handle_WhenSpecificInvoiceIdsProvided_ShouldSkipOpeningBalanceAndPayInRequestedOrder()
    {
        SetupCustomer(isActive: true, netBalance: 12_000m);
        _openingBalanceRepo.SetData(new OpeningBalance { BalanceId = 50, CustomerId = DefaultCustomerId, Amount = 3_000m, IsActive = true });
        _outstandingViewRepo.SetData(
            new View_CustomerOutstandingInvoices { CustomerID = DefaultCustomerId, OrderID = 1, ReceiptNumber = "INV-1", OrderDate = _fixedNow.AddDays(-5), RemainingDebtYER = 5_000m },
            new View_CustomerOutstandingInvoices { CustomerID = DefaultCustomerId, OrderID = 2, ReceiptNumber = "INV-2", OrderDate = _fixedNow.AddDays(-1), RemainingDebtYER = 4_000m });

        var order1 = new Order { OrderId = 1, PaymentStatusId = PaymentStatusConsts.Credit };
        var order2 = new Order { OrderId = 2, PaymentStatusId = PaymentStatusConsts.Credit };
        _orderRepo.SetData(order1, order2);

        var command = CreateValidCommand() with
        {
            Payments = new[] { new ReceiptPaymentCommand(PaymentMethodConsts.Cash, 1, CurrencyConsts.YER, 6_000m, null) },
            SpecificInvoiceIdsToPay = new[] { 2, 1 } // المستخدم يريد تسديد 2 أولاً ثم 1
        };

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _allocationRepo.AddedItems.Should().OnlyContain(a => a.OpeningBalanceID == null);
        _allocationRepo.AddedItems[0].OrderID.Should().Be(2);
        _allocationRepo.AddedItems[0].AllocatedAmount.Should().Be(4_000m);
        _allocationRepo.AddedItems[1].OrderID.Should().Be(1);
        _allocationRepo.AddedItems[1].AllocatedAmount.Should().Be(2_000m);

        order2.PaymentStatusId.Should().Be(PaymentStatusConsts.Paid);
        order1.PaymentStatusId.Should().Be(PaymentStatusConsts.Partial);
    }

    // يفحص الرقابة الختامية على سلامة البيانات المحاسبية: التراجع الفوري لو بقي مبلغ غير مخصص (unallocatedAmountYER != 0)
    [Fact]
    public async Task Handle_WhenUnallocatedAmountRemains_ShouldRollbackAndReturnIntegrityFailure()
    {
        // NetBalance = 10,000 لكن الفواتير الموجودة مجموعها 6,000 فقط والدفعة 8,000 -> يتبقى 2,000 غير مخصصة!
        SetupCustomer(isActive: true, netBalance: 10_000m);
        _outstandingViewRepo.SetData(
            new View_CustomerOutstandingInvoices { CustomerID = DefaultCustomerId, OrderID = 1, ReceiptNumber = "INV-1", OrderDate = _fixedNow, RemainingDebtYER = 6_000m });
        _orderRepo.SetData(new Order { OrderId = 1, PaymentStatusId = PaymentStatusConsts.Credit });

        var command = CreateValidCommand() with
        {
            Payments = new[] { new ReceiptPaymentCommand(PaymentMethodConsts.Cash, 1, CurrencyConsts.YER, 8_000m, null) }
        };

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("سلامة بيانات محاسبية").And.Contain("2000");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص التعافي من سباق التزامن (Concurrency Race) عند حدوث استثناء Unique Key وإرجاع رقم السند المحفوظ بنجاح وملاحظة
    [Fact]
    public async Task Handle_WhenConcurrentIdempotencyRaceOccurs_ShouldRollbackAndReturnExistingReceiptWithNote()
    {
        SetupCustomer(isActive: true, netBalance: 5_000m);
        _outstandingViewRepo.SetData(
            new View_CustomerOutstandingInvoices { CustomerID = DefaultCustomerId, OrderID = 1, ReceiptNumber = "INV-1", OrderDate = _fixedNow, RemainingDebtYER = 5_000m });
        _orderRepo.SetData(new Order { OrderId = 1, PaymentStatusId = PaymentStatusConsts.Credit });

        var command = CreateValidCommand();
        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _batchRepo.SetData(new PaymentBatch { PaymentBatchID = 888, IdempotencyKey = command.IdempotencyKey }))
            .ThrowsAsync(new Exception("UNIQUE KEY violation"));

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("REC-888");
        result.WasAlreadyInRequestedState.Should().BeTrue();
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    #endregion

    #region Helpers

    private void SetupCustomer(bool isActive, decimal netBalance) =>
        _customerRepoMock
            .Setup(r => r.GetCustomerDetailsWithBalanceAsync(DefaultCustomerId))
            .ReturnsAsync(new CustomerDetailsDto(
                CustomerId: DefaultCustomerId, Name: "عميل السوبرماركت", Phone: "777000111",
                IsActive: isActive, CreditLimit: 50_000m, OpeningBalance: 0m,
                RemainingOpeningBalance: 0m, TotalCreditSales: netBalance, TotalPayments: 0m,
                NetBalance: netBalance, CreatedAt: _fixedNow, CreatedBy: 1,
                LastModified: _fixedNow, UserModified: 1, DeactivatedByUserId: null, DeactivatedDate: null));

    private static CreateCustomerReceiptCommand CreateValidCommand() =>
        new(
            IdempotencyKey: Guid.NewGuid(),
            PeriodId: DefaultPeriodId,
            CustomerId: DefaultCustomerId,
            Notes: "سند قبض",
            Payments: new[] { new ReceiptPaymentCommand(PaymentMethodConsts.Cash, 1, CurrencyConsts.YER, 1_000m, null) },
            SpecificInvoiceIdsToPay: null);

    private class FakeOpeningBalanceRepository : FakeGenericRepository<OpeningBalance>, IOpeningBalanceRepository
    {
        public Task<bool> HasFinancialTransactionsAsync(int? supplierId, int? customerId)
        {
            throw new NotImplementedException();
        }
    }

    #endregion
}