using Application.Features.PurchaseInvoices.PurchaseReturns.Commands.CreatePurchaseReturn;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;
using System.Collections;
using System.Linq.Expressions;

namespace Application.UnitTests.Features.PurchaseInvoices.PurchaseReturns.Commands.CreatePurchaseReturn;

public class CreatePurchaseReturnCommandHandlerTests
{
    private readonly Mock<IGenericRepository<PurchaseReturn>> _returnRepoMock;
    private readonly Mock<IGenericRepository<PurchaseReturnItem>> _returnItemRepoMock;
    private readonly Mock<IGenericRepository<PurchaseInvoice>> _invoiceRepoMock;
    private readonly Mock<IGenericRepository<PurchaseInvoiceDetail>> _invoiceDetailRepoMock;
    private readonly Mock<IGenericRepository<InventoryReason>> _reasonRepoMock;
    private readonly Mock<ILocationRepository> _locationRepoMock;
    private readonly Mock<IGenericRepository<InventoryBalance>> _inventoryBalanceRepoMock;
    private readonly Mock<IGenericRepository<InventoryLog>> _inventoryLogRepoMock;
    private readonly Mock<IGenericRepository<PaymentAllocation>> _allocationRepoMock;
    private readonly Mock<IGenericRepository<CashTransaction>> _cashRepoMock;
    private readonly Mock<IGenericRepository<Period>> _periodRepoMock;
    private readonly Mock<IFinancialAccountRepository> _financialAccountRepoMock;
    private readonly Mock<IPaymentMethodCacheService> _paymentMethodCacheMock;
    private readonly Mock<ISequenceGenerator> _sequenceGeneratorMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<IPurchaseInventoryService> _purchaseInventoryServiceMock;

    private readonly CreatePurchaseReturnCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 25, 23, 0, 0);
    private const int DefaultUserId = 7;
    private const int DefaultInvoiceId = 200;
    private const int DefaultLocationId = 1;
    private const int DefaultReasonId = 3;

    public CreatePurchaseReturnCommandHandlerTests()
    {
        _returnRepoMock = new Mock<IGenericRepository<PurchaseReturn>>();
        _returnItemRepoMock = new Mock<IGenericRepository<PurchaseReturnItem>>();
        _invoiceRepoMock = new Mock<IGenericRepository<PurchaseInvoice>>();
        _invoiceDetailRepoMock = new Mock<IGenericRepository<PurchaseInvoiceDetail>>();
        _reasonRepoMock = new Mock<IGenericRepository<InventoryReason>>();
        _locationRepoMock = new Mock<ILocationRepository>();
        _inventoryBalanceRepoMock = new Mock<IGenericRepository<InventoryBalance>>();
        _inventoryLogRepoMock = new Mock<IGenericRepository<InventoryLog>>();
        _allocationRepoMock = new Mock<IGenericRepository<PaymentAllocation>>();
        _cashRepoMock = new Mock<IGenericRepository<CashTransaction>>();
        _periodRepoMock = new Mock<IGenericRepository<Period>>();
        _financialAccountRepoMock = new Mock<IFinancialAccountRepository>();
        _paymentMethodCacheMock = new Mock<IPaymentMethodCacheService>();
        _sequenceGeneratorMock = new Mock<ISequenceGenerator>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _purchaseInventoryServiceMock = new Mock<IPurchaseInventoryService>();

        // تجهيز المسار السعيد الافتراضي
        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        SetupExistingReturnNumber(null);
        SetupReasons(new InventoryReason { ReasonTypeId = DefaultReasonId, IsActive = true, IsPurchaseReturnAllowed = true });
        SetupOriginalInvoice(CreateInvoice(totalAmount: 1_000m, paymentStatusId: PaymentStatusConsts.Credit));
        SetupLocationExists(true);
        SetupInvoiceDetails(CreateDetail(detailId: 10, unitId: 1, productId: 50, qty: 10m, bonus: 0m, subTotalOrig: 1_000m, piecesPerUnit: 6m));
        SetupPreviousReturnItems();
        SetupPreviousReturns();
        SetupPreviousAllocations();
        SetupPreviousCashRefunds();
        SetupInventoryBalances(new InventoryBalance { LocationId = DefaultLocationId, ProductId = 50, Quantity = 100m });
        SetupDefaultPaymentMethods();
        SetupAccounts(
            new FinancialAccount { AccountId = SystemAccountConsts.MainCashAccountId, AccountTypeId = AccountTypeConsts.Cash, BaseCurrencyId = CurrencyConsts.YER, IsActive = true },
            new FinancialAccount { AccountId = 4, AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = CurrencyConsts.YER, IsActive = true },
            new FinancialAccount {AccountId = 5,AccountTypeId = AccountTypeConsts.Bank,BaseCurrencyId = 3,IsActive = true});
        SetupPeriods(new Period { PeriodId = 5, IsActive = true, IsClosed = false, OpenedByUserId = DefaultUserId });
        SetupReturnSequence("PRET-0000001");

        _sut = new CreatePurchaseReturnCommandHandler(
            _returnRepoMock.Object,
            _returnItemRepoMock.Object,
            _invoiceRepoMock.Object,
            _invoiceDetailRepoMock.Object,
            _reasonRepoMock.Object,
            _locationRepoMock.Object,
            _inventoryBalanceRepoMock.Object,
            _inventoryLogRepoMock.Object,
            _allocationRepoMock.Object,
            _cashRepoMock.Object,
            _periodRepoMock.Object,
            _financialAccountRepoMock.Object,
            _paymentMethodCacheMock.Object,
            _sequenceGeneratorMock.Object,
            _dateTimeMock.Object,
            _userMock.Object,
            _unitOfWorkMock.Object,
            _purchaseInventoryServiceMock.Object);
    }

    #region 1. الحمايات الأولية و Idempotency وأسباب الإرجاع (قبل الترانزاكشن)

    // يفحص رفض الأمر برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure(int userId)
    {
        // Arrange
        _userMock.Setup(u => u.UserId).Returns(userId);

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص إرجاع رقم مرتجع المشتريات السابق بنجاح وملاحظة عند تكرار IdempotencyKey دون فتح Transaction
    [Fact]
    public async Task Handle_WhenIdempotencyKeyAlreadyExists_ShouldReturnSuccessWithNoteWithoutOpeningTransaction()
    {
        // Arrange
        SetupExistingReturnNumber("PRET-0000777");

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("PRET-0000777");
        result.WasAlreadyInRequestedState.Should().BeTrue();
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص رفض الأمر إذا كان أحد أسباب الإرجاع غير مخصص لمرتجعات المشتريات (IsPurchaseReturnAllowed == false)
    [Fact]
    public async Task Handle_WhenReasonIsNotAllowedForPurchaseReturn_ShouldReturn400WithoutOpeningTransaction()
    {
        // Arrange
        SetupReasons(new InventoryReason { ReasonTypeId = DefaultReasonId, IsActive = true, IsPurchaseReturnAllowed = false });

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("أسباب الإرجاع");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region 2. فحوصات الفاتورة والمخزن والكميات والمخزون والتوافق المالي (مع Rollback)

    // يفحص التراجع وإرجاع 404 إذا لم توجد فاتورة المشتريات الأصلية أو كانت ملغاة
    [Fact]
    public async Task Handle_WhenOriginalInvoiceNotFound_ShouldRollbackAndReturn404()
    {
        // Arrange
        SetupOriginalInvoice(null);

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص منع إرجاع كمية تتجاوز مجموع (الكمية المشتراة + البونص) بعد طرح المرتجعات السابقة
    [Fact]
    public async Task Handle_WhenCumulativeReturnedExceedsQuantityPlusBonus_ShouldRollbackAndReturn400()
    {
        // Arrange: مشتراة 10 + بونص 2 = 12. أُرجع سابقاً 10 -> المتبقي 2، والمطلوب اليوم 3
        SetupInvoiceDetails(CreateDetail(10, 1, 50, qty: 10m, bonus: 2m, subTotalOrig: 1_200m, piecesPerUnit: 1m));
        SetupPreviousReturnItems(new PurchaseReturnItem { DetailId = 10, QuantityReturned = 10m, SubTotalRefundOriginal = 1_000m, IsActive = true, PurchaseReturn = new PurchaseReturn { IsActive = true } });

        var command = CreateValidCommand() with
        {
            Items = new[] { new CreatePurchaseReturnItemDto(10, DefaultReasonId, QuantityReturned: 3m) }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("تتجاوز الكمية المتبقية").And.Contain("2");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص التراجع والرفض برمز 409 إذا كان الرصيد الفعلي في المخزن لا يكفي لسحب الكمية المرتجعة للمورد
    [Fact]
    public async Task Handle_WhenBranchInventoryIsInsufficient_ShouldRollbackAndReturn409()
    {
        // Arrange: المرتجع 2 كرتون × 6 = 12 حبة، بينما المتاح في المخزن 5 حبات فقط
        SetupInventoryBalances(new InventoryBalance { LocationId = DefaultLocationId, ProductId = 50, Quantity = 5m });

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("5").And.Contain("12");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص رفض المرتجع عند وجود مبلغ مسترد من المورد دون تحديد الحساب المالي وطريقة الاستلام
    [Fact]
    public async Task Handle_WhenCashRefundFromSupplierRequiredButAccountOrMethodMissing_ShouldRollbackAndReturn400()
    {
        // Arrange: الفاتورة مدفوعة بالكامل (1,000) -> أي مرتجع يتطلب استرداداً مالياً من المورد
        SetupOriginalInvoice(CreateInvoice(totalAmount: 1_000m, paymentStatusId: PaymentStatusConsts.Paid));
        SetupPreviousAllocations(CreateAllocation(1_000m));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("يرجى تحديد الحساب المالي وطريقة الاستلام");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص رفض الاسترداد إذا كان نوع الحساب المالي لا يتوافق محاسبياً مع طريقة الاستلام (اختبار للإصلاح #1)
    [Fact]
    public async Task Handle_WhenCashRefundAccountIsIncompatibleWithMethod_ShouldRollbackAndReturn400()
    {
        // Arrange: فاتورة مدفوعة، محاولة استلام تحويل بنكي (BankTransfer) في الصندوق النقدي رقم 1!
        SetupOriginalInvoice(CreateInvoice(totalAmount: 1_000m, paymentStatusId: PaymentStatusConsts.Paid));
        SetupPreviousAllocations(CreateAllocation(1_000m));

        var command = CreateValidCommand() with
        {
            CashRefundAccountId = SystemAccountConsts.MainCashAccountId,
            CashRefundMethodId = PaymentMethodConsts.BankTransfer,
            CashRefundReferenceNumber = "TR-1",
            PeriodId = 5
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("لا يتوافق محاسبياً");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص اشتراط وجود وردية مفتوحة ومملوكة للمستخدم عند توريد المبلغ المسترد إلى الصندوق الرئيسي رقم 1
    [Fact]
    public async Task Handle_WhenCashRefundToMainCashAccountWithAnotherCashiersPeriod_ShouldRollbackAndReturn400()
    {
        // Arrange
        SetupOriginalInvoice(CreateInvoice(totalAmount: 1_000m, paymentStatusId: PaymentStatusConsts.Paid));
        SetupPreviousAllocations(CreateAllocation(1_000m));
        SetupPeriods(new Period { PeriodId = 5, IsActive = true, IsClosed = false, OpenedByUserId = 99 }); // كاشير آخر

        var command = CreateValidCommand() with
        {
            CashRefundAccountId = SystemAccountConsts.MainCashAccountId,
            CashRefundMethodId = PaymentMethodConsts.Cash,
            PeriodId = 5
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("الوردية المحددة غير صالحة");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region 3. المسارات السعيدة (آجل، جزئي + استرداد بعملة أجنبية، استرداد الهللات مع البونص، وتغيير المخزن)

    // يفحص المسار السعيد لمرتجع على فاتورة آجلة (ضمن الدين): خصم المخزون وتوثيق InventoryLog سالب، عدم إنشاء CashTransaction، وبقاء الفاتورة Credit
    [Fact]
    public async Task Handle_WhenCreditInvoiceReturnedWithinDebt_ShouldDeductStockWithoutCashTransactionAndKeepCredit()
    {
        // Arrange: فاتورة آجلة 1,000، إرجاع 2 كرتون × 6 = 12 حبة بقيمة 200 -> خصم من الدين 200، المتبقي 800
        var invoice = CreateInvoice(totalAmount: 1_000m, paymentStatusId: PaymentStatusConsts.Credit);
        var balance = new InventoryBalance { LocationId = DefaultLocationId, ProductId = 50, Quantity = 100m };

        SetupOriginalInvoice(invoice);
        SetupInventoryBalances(balance);

        var addedReturns = CaptureAddedReturns();
        var addedLogs = CaptureAddedLogs();
        var addedCash = CaptureAddedCashTransactions();

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be("PRET-0000001");

        balance.Quantity.Should().Be(88m); // 100 - 12
        addedLogs.Should().ContainSingle();
        addedLogs[0].ChangeQuantity.Should().Be(-12m);
        addedLogs[0].BalanceAfterChange.Should().Be(88m);

        addedReturns.Should().ContainSingle();
        addedReturns[0].TotalCreditAmount.Should().Be(200m);

        invoice.PaymentStatusId.Should().Be(PaymentStatusConsts.Credit);
        addedCash.Should().BeEmpty();
        // التحقق من استدعاء خدمة إعادة حساب متوسط التكلفة (WAC) بـ isAddingBack = false
        _purchaseInventoryServiceMock.Verify(s => s.AdjustCostOnReversalAsync(
            It.Is<IReadOnlyDictionary<int, (decimal BasePieces, decimal ValueYER)>>(d =>
                d.ContainsKey(50) && d[50].BasePieces == 12m && d[50].ValueYER == 200m),
            false,
            DefaultUserId,
            _fixedNow), Times.Once);

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص مرتجعاً على فاتورة مدفوعة جزئياً بعملة أجنبية (سعودي × 140) يتجاوز الدين المتبقي: يطفئ الدين ويحول الفاتورة إلى Paid ويسجل سند قبض بنكي بالعملة الأجنبية واليمني
    [Fact]
    public async Task Handle_WhenForeignCurrencyPartialInvoiceReturnExceedsDebt_ShouldWipeDebtMarkPaidAndRecordBankReceiptIn()
    {
        // Arrange:
        // فاتورة 1,000 سعودي (صرف 140)، دُفع منها 400 سعودي -> الدين المتبقي 600 سعودي
        // المرتجع اليوم 8 وحدات بقيمة 800 سعودي -> يطفئ الدين (600) وتصبح الفاتورة Paid، ويُسترد للبنك 200 سعودي = 28,000 يمني!
        const int sarCurrencyId = 3;
        var invoice = CreateInvoice(totalAmount: 1_000m, paymentStatusId: PaymentStatusConsts.Partial, currencyId: sarCurrencyId, exchangeRate: 140m);
        SetupOriginalInvoice(invoice);
        SetupPreviousAllocations(CreateAllocation(400m));

        var addedCash = CaptureAddedCashTransactions();

        var command = CreateValidCommand() with
        {
            CashRefundAccountId = 5,
            CashRefundMethodId = PaymentMethodConsts.BankTransfer,
            CashRefundReferenceNumber = "  TR-REFUND-1  ",
            Items = new[] { new CreatePurchaseReturnItemDto(10, DefaultReasonId, QuantityReturned: 8m) }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        invoice.PaymentStatusId.Should().Be(PaymentStatusConsts.Paid); // أُطفئ كامل الدين

        addedCash.Should().ContainSingle();
        var receipt = addedCash[0];
        receipt.AccountId.Should().Be(5);
        receipt.MethodId.Should().Be(PaymentMethodConsts.BankTransfer);
        receipt.CurrencyId.Should().Be(sarCurrencyId);
        receipt.TransactionType.Should().Be(TransactionTypes.Receipt);
        receipt.CashFlowDirection.Should().Be(CashFlowDirections.In);
        receipt.IsIncome.Should().BeTrue();
        receipt.OriginalAmount.Should().Be(200m);
        receipt.ExchangeRateUsed.Should().Be(140m);
        receipt.AmountYer.Should().Be(28_000m); // 200 × 140
        receipt.ReferenceNumber.Should().Be("TR-REFUND-1");
    }

    // يفحص استرداد هللات التقريب للقطعة الأخيرة مع احتساب البونص في السعر الصافي للوحدة (100 ÷ (2 + 1 بونص))
    [Fact]
    public async Task Handle_WhenFinalUnitWithBonusAndFractionalPriceIsReturned_ShouldRecoverExactRoundingHalalas()
    {
        // Arrange: اشترى 2 + 1 بونص = 3 وحدات بمبلغ 100. أرجع سابقاً وحدتين بـ 66.66 -> الأخيرة يجب أن تكون 33.34 بالضبط
        SetupOriginalInvoice(CreateInvoice(totalAmount: 100m, paymentStatusId: PaymentStatusConsts.Credit));
        SetupInvoiceDetails(CreateDetail(10, 1, 50, qty: 2m, bonus: 1m, subTotalOrig: 100m, piecesPerUnit: 1m));
        SetupPreviousReturnItems(new PurchaseReturnItem { DetailId = 10, QuantityReturned = 2m, SubTotalRefundOriginal = 66.66m, IsActive = true, PurchaseReturn = new PurchaseReturn { IsActive = true } });
        SetupPreviousReturns(new PurchaseReturn { PurchaseReturnId = 1, PurchaseInvoiceId = DefaultInvoiceId, TotalCreditAmount = 66.66m, IsActive = true });

        var addedReturns = CaptureAddedReturns();
        var command = CreateValidCommand() with
        {
            Items = new[] { new CreatePurchaseReturnItemDto(10, DefaultReasonId, QuantityReturned: 1m) }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        addedReturns[0].TotalCreditAmount.Should().Be(33.34m);
        addedReturns[0].PurchaseReturnItems.First().SubTotalRefundOriginal.Should().Be(33.34m);
    }

    // يفحص سحب البضاعة المرتجعة من مخزن مختلف (LocationId = 2) عن مخزن الفاتورة الأصلية (LocationId = 1) عند تحديده في الأمر
    [Fact]
    public async Task Handle_WhenCustomLocationIdProvided_ShouldDeductStockFromCustomLocation()
    {
        // Arrange
        var branch1Bal = new InventoryBalance { LocationId = 1, ProductId = 50, Quantity = 100m };
        var branch2Bal = new InventoryBalance { LocationId = 2, ProductId = 50, Quantity = 50m };
        SetupInventoryBalances(branch1Bal, branch2Bal);

        var addedReturns = CaptureAddedReturns();
        var command = CreateValidCommand() with { LocationId = 2 };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        branch1Bal.Quantity.Should().Be(100m); // لم يُخصم من الفرع 1
        branch2Bal.Quantity.Should().Be(38m);  // خُصم 12 من الفرع 2
        addedReturns[0].LocationId.Should().Be(2);
    }

    #endregion

    #region 4. معالجة الاستثناءات وسباق التزامن (Concurrency)

    // يفحص عمل Rollback وإرجاع 500 عند حدوث استثناء مفاجئ أثناء الحفظ
    [Fact]
    public async Task Handle_WhenUnexpectedExceptionOccurs_ShouldRollbackAndReturn500()
    {
        // Arrange
        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("DB Failure"));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(500);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    // يفحص التعافي من سباق التزامن (Concurrency): عند حدوث استثناء ووجود المرتجع محفوظاً بنفس IdempotencyKey يرجع رقمه بنجاح مع ملاحظة
    [Fact]
    public async Task Handle_WhenConcurrentIdempotencyRaceOccurs_ShouldRollbackAndReturnExistingReturnNumberWithNote()
    {
        // Arrange
        _returnRepoMock
            .SetupSequence(r => r.GetAsync(
                It.IsAny<Expression<Func<PurchaseReturn, bool>>>(),
                It.IsAny<Expression<Func<PurchaseReturn, string>>>()))
            .ReturnsAsync((string?)null)
            .ReturnsAsync("PRET-0000888");

        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("UNIQUE KEY violation"));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("PRET-0000888");
        result.WasAlreadyInRequestedState.Should().BeTrue();
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    #endregion

    #region Helpers & Builders

    private void SetupExistingReturnNumber(string? returnNo) =>
        _returnRepoMock
            .Setup(r => r.GetAsync(
                It.IsAny<Expression<Func<PurchaseReturn, bool>>>(),
                It.IsAny<Expression<Func<PurchaseReturn, string>>>()))
            .ReturnsAsync(returnNo);

    private void SetupReasons(params InventoryReason[] reasons) => SetupProjectedGetAll(_reasonRepoMock, reasons);
    private void SetupOriginalInvoice(PurchaseInvoice? invoice) => _invoiceRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PurchaseInvoice, bool>>>())).ReturnsAsync(invoice);
    private void SetupLocationExists(bool exists) => _locationRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Location, bool>>>())).ReturnsAsync(exists);
    private void SetupInvoiceDetails(params PurchaseInvoiceDetail[] details) => SetupProjectedGetAll(_invoiceDetailRepoMock, details);
    private void SetupPreviousReturnItems(params PurchaseReturnItem[] items) => SetupProjectedGetAll(_returnItemRepoMock, items);
    private void SetupPreviousReturns(params PurchaseReturn[] returns) => SetupProjectedGetAll(_returnRepoMock, returns);
    private void SetupPreviousAllocations(params PaymentAllocation[] allocations) => SetupProjectedGetAll(_allocationRepoMock, allocations);
    private void SetupPreviousCashRefunds(params CashTransaction[] transactions) => SetupProjectedGetAll(_cashRepoMock, transactions);
    private void SetupAccounts(params FinancialAccount[] accounts) => SetupProjectedGet(_financialAccountRepoMock, accounts);
    private void SetupPeriods(params Period[] periods) => SetupProjectedGet(_periodRepoMock, periods);
    private void SetupReturnSequence(string returnNo) => _sequenceGeneratorMock.Setup(s => s.GetNextPurchaseReturnNumberAsync(It.IsAny<CancellationToken>())).ReturnsAsync(returnNo);

    private void SetupInventoryBalances(params InventoryBalance[] balances) =>
        _inventoryBalanceRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>()))
            .ReturnsAsync((Expression<Func<InventoryBalance, bool>> pred) => balances.Where(pred.Compile()).ToList());

    private void SetupDefaultPaymentMethods() =>
        _paymentMethodCacheMock
            .Setup(c => c.GetActivePaymentMethodsAsync())
            .ReturnsAsync(new Dictionary<int, PaymentMethodCacheItem>
            {
                [PaymentMethodConsts.Cash] = new(false, "كاش"),
                [PaymentMethodConsts.BankTransfer] = new(true, "تحويل بنكي"),
                [PaymentMethodConsts.CreditCard] = new(true, "بطاقة شبكة")
            });

    private List<PurchaseReturn> CaptureAddedReturns()
    {
        var list = new List<PurchaseReturn>();
        _returnRepoMock.Setup(r => r.AddAsync(It.IsAny<PurchaseReturn>())).Callback<PurchaseReturn>(r => list.Add(r)).ReturnsAsync((PurchaseReturn r) => r);
        return list;
    }

    private List<InventoryLog> CaptureAddedLogs()
    {
        var list = new List<InventoryLog>();
        _inventoryLogRepoMock.Setup(r => r.AddAsync(It.IsAny<InventoryLog>())).Callback<InventoryLog>(l => list.Add(l)).ReturnsAsync((InventoryLog l) => l);
        return list;
    }

    private List<CashTransaction> CaptureAddedCashTransactions()
    {
        var list = new List<CashTransaction>();
        _cashRepoMock.Setup(r => r.AddAsync(It.IsAny<CashTransaction>())).Callback<CashTransaction>(c => list.Add(c)).ReturnsAsync((CashTransaction c) => c);
        return list;
    }

    private static void SetupProjectedGet<TRepo, TEntity>(Mock<TRepo> repoMock, IEnumerable<TEntity> source)
        where TRepo : class, IGenericRepository<TEntity>
        where TEntity : class
    {
        repoMock
            .Setup(r => r.GetAsync(
                It.IsAny<Expression<Func<TEntity, bool>>>(),
                It.IsAny<Expression<Func<TEntity, It.IsAnyType>>>()))
            .Returns(new InvocationFunc(invocation =>
            {
                var predicate = ((Expression<Func<TEntity, bool>>)invocation.Arguments[0]).Compile();
                var selector = ((LambdaExpression)invocation.Arguments[1]).Compile();
                var match = source.FirstOrDefault(predicate);

                var resultType = invocation.Method.GetGenericArguments()[0];
                object? value = match is null
                    ? (resultType.IsValueType ? Activator.CreateInstance(resultType) : null)
                    : selector.DynamicInvoke(match);

                var fromResult = typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(resultType);
                return fromResult.Invoke(null, new[] { value })!;
            }));
    }

    private static void SetupProjectedGetAll<TRepo, TEntity>(Mock<TRepo> repoMock, IEnumerable<TEntity> source)
        where TRepo : class, IGenericRepository<TEntity>
        where TEntity : class
    {
        repoMock
            .Setup(r => r.GetAllAsync(
                It.IsAny<Expression<Func<TEntity, It.IsAnyType>>>(),
                It.IsAny<Expression<Func<TEntity, bool>>?>(),
                It.IsAny<Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>?>()))
            .Returns(new InvocationFunc(invocation =>
            {
                var selector = ((LambdaExpression)invocation.Arguments[0]).Compile();
                var predicateExpr = invocation.Arguments[1] as Expression<Func<TEntity, bool>>;
                var filtered = predicateExpr is null ? source : source.Where(predicateExpr.Compile());

                var resultType = invocation.Method.GetGenericArguments()[0];
                var listType = typeof(List<>).MakeGenericType(resultType);
                var list = (IList)Activator.CreateInstance(listType)!;

                foreach (var item in filtered)
                    list.Add(selector.DynamicInvoke(item));

                var readOnlyListType = typeof(IReadOnlyList<>).MakeGenericType(resultType);
                var fromResult = typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(readOnlyListType);
                return fromResult.Invoke(null, new object[] { list })!;
            }));
    }

    private static PurchaseInvoice CreateInvoice(
        decimal totalAmount, int paymentStatusId, int currencyId = CurrencyConsts.YER, decimal exchangeRate = 1m) =>
        new()
        {
            InvoiceId = DefaultInvoiceId,
            InvoiceNumber = "PUR-0000200",
            SupplierId = 10,
            LocationId = DefaultLocationId,
            CurrencyId = currencyId,
            ExchangeRate = exchangeRate,
            TotalAmount = totalAmount,
            PaymentStatusId = paymentStatusId,
            IsActive = true
        };

    private static PurchaseInvoiceDetail CreateDetail(
        int detailId, int unitId, int productId, decimal qty, decimal bonus, decimal subTotalOrig, decimal piecesPerUnit) =>
        new()
        {
            DetailId = detailId,
            InvoiceId = DefaultInvoiceId,
            UnitId = unitId,
            Quantity = qty,
            BonusQuantity = bonus,
            PiecesPerUnitSnapshot = piecesPerUnit,
            TaxAmountOriginal = 0m,
            SubTotalOriginal = subTotalOrig,
            IsActive = true,
            Unit = new ProductUnit { UnitId = unitId, ProductId = productId, Product = new Product { Name = "منتج مورد" } }
        };

    private static PaymentAllocation CreateAllocation(decimal allocatedAmount) =>
        new()
        {
            PurchaseInvoiceID = DefaultInvoiceId,
            AllocatedAmount = allocatedAmount,
            IsActive = true,
            CashTransaction = new CashTransaction { IsActive = true, IsIncome = false, CashFlowDirection = CashFlowDirections.Out },
            PaymentBatch = new PaymentBatch { IsActive = true }
        };

    private static CreatePurchaseReturnCommand CreateValidCommand() =>
        new(
            IdempotencyKey: Guid.NewGuid(),
            PurchaseInvoiceId: DefaultInvoiceId,
            LocationId: null,
            PeriodId: null,
            CashRefundAccountId: null,
            CashRefundMethodId: null,
            CashRefundReferenceNumber: null,
            Notes: "مرتجع مشتريات",
            Items: new[] { new CreatePurchaseReturnItemDto(DetailId: 10, ReasonTypeId: DefaultReasonId, QuantityReturned: 2m) });

    #endregion
}