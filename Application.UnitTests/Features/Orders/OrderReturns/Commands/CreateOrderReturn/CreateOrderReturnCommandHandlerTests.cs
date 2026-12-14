using System.Collections;
using System.Linq.Expressions;
using Application.Features.Orders.OrderReturns.Commands.CreateOrderReturn;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Orders.OrderReturns.Commands.CreateOrderReturn;

public class CreateOrderReturnCommandHandlerTests
{
    private readonly Mock<IGenericRepository<OrderReturn>> _orderReturnRepoMock;
    private readonly Mock<IGenericRepository<OrderReturnItem>> _orderReturnItemRepoMock;
    private readonly Mock<IGenericRepository<Order>> _orderRepoMock;
    private readonly Mock<IGenericRepository<OrderDetail>> _orderDetailRepoMock;
    private readonly Mock<IGenericRepository<InventoryBalance>> _inventoryBalanceRepoMock;
    private readonly Mock<IGenericRepository<InventoryLog>> _inventoryLogRepoMock;
    private readonly Mock<IGenericRepository<InventoryReason>> _reasonRepoMock;
    private readonly Mock<IGenericRepository<PaymentAllocation>> _allocationRepoMock;
    private readonly Mock<IGenericRepository<CashTransaction>> _cashTransRepoMock;
    private readonly Mock<IGenericRepository<Period>> _periodRepoMock;
    private readonly Mock<IFinancialAccountRepository> _financialAccountRepoMock;
    private readonly Mock<ISequenceGenerator> _sequenceGeneratorMock;
    private readonly Mock<ICurrentUserService> _currentUserMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<ISettingsCacheService> _settingsCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;

    private readonly CreateOrderReturnCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 25, 15, 0, 0);
    private const int DefaultCashierId = 7;
    private const int DefaultCurrentPeriodId = 5;
    private const int DefaultOriginalPeriodId = 4;
    private const int DefaultLocationId = 1;
    private const int DefaultOrderId = 100;
    private const int DefaultReasonId = 2;

    public CreateOrderReturnCommandHandlerTests()
    {
        _orderReturnRepoMock = new Mock<IGenericRepository<OrderReturn>>();
        _orderReturnItemRepoMock = new Mock<IGenericRepository<OrderReturnItem>>();
        _orderRepoMock = new Mock<IGenericRepository<Order>>();
        _orderDetailRepoMock = new Mock<IGenericRepository<OrderDetail>>();
        _inventoryBalanceRepoMock = new Mock<IGenericRepository<InventoryBalance>>();
        _inventoryLogRepoMock = new Mock<IGenericRepository<InventoryLog>>();
        _reasonRepoMock = new Mock<IGenericRepository<InventoryReason>>();
        _allocationRepoMock = new Mock<IGenericRepository<PaymentAllocation>>();
        _cashTransRepoMock = new Mock<IGenericRepository<CashTransaction>>();
        _periodRepoMock = new Mock<IGenericRepository<Period>>();
        _financialAccountRepoMock = new Mock<IFinancialAccountRepository>();
        _sequenceGeneratorMock = new Mock<ISequenceGenerator>();
        _currentUserMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _settingsCacheMock = new Mock<ISettingsCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        // التجهيز الافتراضي للمسار السعيد
        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _currentUserMock.Setup(u => u.UserId).Returns(DefaultCashierId);

        SetupExistingReturnNumber(null);
        SetupReasons(new InventoryReason { ReasonTypeId = DefaultReasonId, IsActive = true, IsSalesReturnAllowed = true });
        SetupPeriods(
            CreatePeriod(DefaultCurrentPeriodId, DefaultCashierId, DefaultLocationId),
            CreatePeriod(DefaultOriginalPeriodId, openedByUserId: 99, DefaultLocationId, isClosed: true));

        SetupOriginalOrder(CreateOrder(totalAmountYer: 2_000m, paymentStatusId: PaymentStatusConsts.Paid));
        SetupMaxReturnDays(7);
        SetupRounding100(enabled: false);

        SetupOriginalOrderDetails(CreateOrderDetail(detailId: 10, unitId: 1, productId: 50, qty: 4m, subTotalYer: 2_000m, piecesPerUnit: 6m));
        SetupPreviousReturnItems();
        SetupPreviousOrderReturns();
        SetupPreviousAllocations(CreateAllocation(2_000m));
        SetupPreviousCashRefunds();

        SetupMainCashAccount(isActive: true, accountTypeId: AccountTypeConsts.Cash);
        SetupDrawerBalance(50_000m);
        SetupReturnSequence("RET-0000001");
        SetupInventoryBalances(new InventoryBalance { LocationId = DefaultLocationId, ProductId = 50, Quantity = 10m });

        _sut = new CreateOrderReturnCommandHandler(
            _orderReturnRepoMock.Object,
            _orderReturnItemRepoMock.Object,
            _orderRepoMock.Object,
            _orderDetailRepoMock.Object,
            _inventoryBalanceRepoMock.Object,
            _inventoryLogRepoMock.Object,
            _reasonRepoMock.Object,
            _allocationRepoMock.Object,
            _cashTransRepoMock.Object,
            _periodRepoMock.Object,
            _financialAccountRepoMock.Object,
            _sequenceGeneratorMock.Object,
            _currentUserMock.Object,
            _unitOfWorkMock.Object,
            _settingsCacheMock.Object,
            _dateTimeMock.Object);
    }

    #region 1. الحماية الأولية، Idempotency، وأسباب الإرجاع (قبل فتح الترانزاكشن)

    // يفحص رفض الطلب برمز 401 إذا كان معرف الكاشير غير صالح (صفر أو سالب)
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenCashierIdIsInvalid_ShouldReturn401Failure(int cashierId)
    {
        // Arrange
        _currentUserMock.Setup(u => u.UserId).Returns(cashierId);

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص إرجاع رقم إيصال المرتجع السابق بنجاح وملاحظة عند تكرار نفس IdempotencyKey دون فتح Transaction
    [Fact]
    public async Task Handle_WhenIdempotencyKeyAlreadyExists_ShouldReturnSuccessWithNoteWithoutOpeningTransaction()
    {
        // Arrange
        SetupExistingReturnNumber("RET-0000777");

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("RET-0000777");
        result.WasAlreadyInRequestedState.Should().BeTrue();
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص رفض الطلب إذا كانت قائمة الأصناف فارغة أو بها تكرار لنفس OrderDetailId قبل فتح الترانزاكشن
    [Fact]
    public async Task Handle_WhenDuplicateOrderDetailIdInRequest_ShouldReturnFailureWithoutOpeningTransaction()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Items = new List<OrderReturnItemCommand>
            {
                new(10, 1m, 0m, DefaultReasonId),
                new(10, 1m, 0m, DefaultReasonId)
            }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("لا يمكن تكرار نفس سطر الفاتورة");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص رفض الطلب إذا كان أحد أسباب الإرجاع غير موجود أو معطلاً أو غير مسموح به لمرتجعات المبيعات
    [Fact]
    public async Task Handle_WhenReturnReasonIsNotAllowedForSalesReturn_ShouldReturnFailureWithoutOpeningTransaction()
    {
        // Arrange: السبب موجود لكن IsSalesReturnAllowed = false
        SetupReasons(new InventoryReason { ReasonTypeId = DefaultReasonId, IsActive = true, IsSalesReturnAllowed = false });

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("أحد أسباب الإرجاع");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region 2. فحوصات الوردية، الفرع، المدة الزمنية، الفاتورة الأصلية، والكميات (مع Rollback)

    // يفحص التراجع والرفض إذا كانت وردية الكاشير غير موجودة أو مغلقة أو معطلة
    [Theory]
    [InlineData(false, false, false)] // غير موجودة
    [InlineData(true, true, true)]    // مغلقة
    [InlineData(true, false, false)]  // معطلة
    public async Task Handle_WhenCurrentPeriodIsInvalidClosedOrInactive_ShouldRollbackAndReturnFailure(
        bool exists, bool isClosed, bool isActive)
    {
        // Arrange
        if (exists)
            SetupPeriods(CreatePeriod(DefaultCurrentPeriodId, DefaultCashierId, DefaultLocationId, isClosed, isActive));
        else
            SetupPeriods();

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("وردية العمل الحالية غير صالحة");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص منع عمل مرتجع على وردية تخص كاشيراً آخر والتراجع عن الترانزاكشن
    [Fact]
    public async Task Handle_WhenCurrentPeriodBelongsToAnotherCashier_ShouldRollbackAndReturnFailure()
    {
        // Arrange
        SetupPeriods(CreatePeriod(DefaultCurrentPeriodId, openedByUserId: 99, DefaultLocationId));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("تخص كاشيراً آخر");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص الرفض والتراجع إذا كانت الفاتورة الأصلية غير موجودة أو ملغاة
    [Fact]
    public async Task Handle_WhenOriginalOrderNotFound_ShouldRollbackAndReturnFailure()
    {
        // Arrange
        SetupOriginalOrder(null);

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("غير موجودة أو ملغاة");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص منع المرتجع عند تجاوز الفاتورة المدة الزمنية المسموحة للاسترجاع من جدول الإعدادات
    [Fact]
    public async Task Handle_WhenOrderExceedsMaxReturnDays_ShouldRollbackAndReturnFailure()
    {
        // Arrange: المسموح 7 أيام، بينما الفاتورة صدرت قبل 8 أيام
        SetupMaxReturnDays(7);
        SetupOriginalOrder(CreateOrder(totalAmountYer: 2_000m, orderDate: _fixedNow.AddDays(-8)));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("تجاوزت الفاتورة المدة المسموحة");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص منع إرجاع فاتورة في فرع/معرض مختلف عن الفرع الذي صدرت منه الفاتورة الأصلية
    [Fact]
    public async Task Handle_WhenOriginalOrderBelongsToDifferentBranch_ShouldRollbackAndReturnFailure()
    {
        // Arrange: الوردية الحالية في الفرع 1 بينما الفاتورة الأصلية صدرت من الفرع 2
        SetupPeriods(
            CreatePeriod(DefaultCurrentPeriodId, DefaultCashierId, locationId: 1),
            CreatePeriod(DefaultOriginalPeriodId, openedByUserId: 99, locationId: 2, isClosed: true));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("نفس الفرع/المعرض");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص رفض إرجاع صنف تم بيعه بلقطة (IsReturnableSnapshot = false)
    [Fact]
    public async Task Handle_WhenItemIsMarkedNonReturnableSnapshot_ShouldRollbackAndReturnFailure()
    {
        // Arrange
        SetupOriginalOrderDetails(CreateOrderDetail(detailId: 10, unitId: 1, productId: 50, qty: 4m, subTotalYer: 2_000m, isReturnable: false));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("غير قابل للاسترجاع");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص منع إرجاع كمية تتجاوز الكمية المتبقية في الفاتورة بعد احتساب المرتجعات السابقة الفعالة
    [Fact]
    public async Task Handle_WhenCumulativeReturnedQuantityExceedsOriginalQuantity_ShouldRollbackAndReturnFailure()
    {
        // Arrange: الأصلي 4، أُرجع سابقاً 3 -> المتبقي 1 فقط، والطلب اليوم يحاول إرجاع 2
        SetupPreviousReturnItems(CreatePreviousReturnItem(detailId: 10, qtyReturned: 3m, subTotalRefundYer: 1_500m));

        var command = CreateValidCommand() with
        {
            Items = new List<OrderReturnItemCommand> { new(10, QuantityReturned: 2m, DamagedQuantity: 0m, DefaultReasonId) }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("تتجاوز الكمية المتبقية").And.Contain("1");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص رفض المرتجع إذا كانت قيمة الفاتورة المالية قد استُردت بالكامل في مرتجعات سابقة
    [Fact]
    public async Task Handle_WhenOrderWasAlreadyFullyRefundedFinancially_ShouldRollbackAndReturnFailure()
    {
        // Arrange: إجمالي الفاتورة 2,000 ومجموع المرتجعات السابقة 2,000
        SetupPreviousOrderReturns(new OrderReturn { ReturnId = 1, OrderId = DefaultOrderId, TotalRefundAmount = 2_000m, IsActive = true });

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("تم استرداد كامل قيمتها المالية مسبقاً");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص التراجع والرفض إذا كان هناك رد نقدي ورصيد الصندوق الرئيسي لا يكفي لتغطيته
    [Fact]
    public async Task Handle_WhenDrawerBalanceIsInsufficientForCashRefund_ShouldRollbackAndReturnFailure()
    {
        // Arrange: المطلوب رده نقداً 1,000 بينما رصيد الدرج 500 فقط
        SetupDrawerBalance(500m);

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("رصيد درج الوردية الحالية المتاح").And.Contain("لا يكفي");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region 3. المسارات المالية والمخزنية (سليم/تالف، إطفاء الدين والرد النقدي، استرداد الهللات، والجبر)

    // يفحص المسار السعيد لمرتجع فاتورة مدفوعة كاش مع وجود كمية سليمة وتالفة: يعيد السليم فقط للمخزون بمعامل التحويل التاريخي ويصرف النقدية من الصندوق الرئيسي
    [Fact]
    public async Task Handle_WhenCashPaidOrderReturnedWithGoodAndDamagedQty_ShouldRestockOnlyGoodQtyAndCreateCashRefundOut()
    {
        // Arrange:
        // الفاتورة 4 كراتين × 6 حبات = 2,000 (سعر الكرتون 500)
        // المرتجع اليوم: 3 كراتين (منها 1 تالف و 2 سليم) -> الرد النقدي 1,500، ويعاد للمخزون 2 × 6 = 12 حبة فقط
        var balance = new InventoryBalance { LocationId = DefaultLocationId, ProductId = 50, Quantity = 10m };
        SetupInventoryBalances(balance);

        var addedReturns = CaptureAddedOrderReturns();
        var addedLogs = CaptureAddedInventoryLogs();
        var addedCashTxs = CaptureAddedCashTransactions();

        var command = CreateValidCommand() with
        {
            Items = new List<OrderReturnItemCommand>
            {
                new(OrderDetailId: 10, QuantityReturned: 3m, DamagedQuantity: 1m, ReasonTypeId: DefaultReasonId)
            }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert: النتيجة
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("RET-0000001");

        // Assert: رأس المرتجع وتفاصيله (توثيق التالف)
        addedReturns.Should().ContainSingle();
        var orderReturn = addedReturns[0];
        orderReturn.TotalRefundAmount.Should().Be(1_500m);
        orderReturn.RefundStatusId.Should().Be(PaymentStatusConsts.Paid);
        orderReturn.RoundingAdjustmentYer.Should().Be(0m);
        orderReturn.OrderReturnItems.Should().ContainSingle();
        orderReturn.OrderReturnItems.First().QuantityReturned.Should().Be(3m);
        orderReturn.OrderReturnItems.First().DamagedQuantity.Should().Be(1m);

        // Assert: المخزون (زاد بـ 12 حبة فقط: 10 + 12 = 22)
        balance.Quantity.Should().Be(22m);
        addedLogs.Should().ContainSingle();
        addedLogs[0].ChangeQuantity.Should().Be(12m);
        addedLogs[0].BalanceAfterChange.Should().Be(22m);
        addedLogs[0].ReasonTypeId.Should().Be(DefaultReasonId);

        // Assert: سند الصرف النقدي من الصندوق الرئيسي
        addedCashTxs.Should().ContainSingle();
        var refundTx = addedCashTxs[0];
        refundTx.AccountId.Should().Be(SystemAccountConsts.MainCashAccountId);
        refundTx.MethodId.Should().Be(PaymentMethodConsts.Cash);
        refundTx.CurrencyId.Should().Be(CurrencyConsts.YER);
        refundTx.TransactionType.Should().Be(TransactionTypes.Refund);
        refundTx.CashFlowDirection.Should().Be(CashFlowDirections.Out);
        refundTx.IsIncome.Should().BeFalse();
        refundTx.AmountYer.Should().Be(1_500m);

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص المعادلة المحاسبية لفاتورة مدفوعة جزئياً: يطفئ المرتجع كامل الدين المتبقي ويحول الفاتورة إلى Paid ويرد الفائض نقداً بحالة Partial
    [Fact]
    public async Task Handle_WhenPartialPaidOrderReturnedAndRefundExceedsRemainingDebt_ShouldWipeDebtMarkOrderPaidAndRefundExcessCash()
    {
        // Arrange:
        // فاتورة 10,000، دفع العميل سابقاً 4,000 -> الدين الحالي = 6,000
        // العميل يرجع اليوم بضاعة قيمتها 8,000 -> يُطفأ الدين 6,000 بالكامل وتصبح الفاتورة Paid، ويُصرف له نقداً 2,000 فقط!
        var order = CreateOrder(totalAmountYer: 10_000m, paymentStatusId: PaymentStatusConsts.Partial);
        SetupOriginalOrder(order);
        SetupOriginalOrderDetails(CreateOrderDetail(detailId: 10, unitId: 1, productId: 50, qty: 10m, subTotalYer: 10_000m, piecesPerUnit: 1m));
        SetupPreviousAllocations(CreateAllocation(4_000m));

        var addedReturns = CaptureAddedOrderReturns();
        var addedCashTxs = CaptureAddedCashTransactions();

        var command = CreateValidCommand() with
        {
            Items = new List<OrderReturnItemCommand> { new(10, QuantityReturned: 8m, DamagedQuantity: 0m, DefaultReasonId) }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        order.PaymentStatusId.Should().Be(PaymentStatusConsts.Paid); // أُطفئ الدين فتحولت إلى مدفوعة

        addedReturns[0].TotalRefundAmount.Should().Be(8_000m);
        addedReturns[0].RefundStatusId.Should().Be(PaymentStatusConsts.Partial); // جزء دين + جزء كاش

        addedCashTxs.Should().ContainSingle();
        addedCashTxs[0].AmountYer.Should().Be(2_000m); // الفائض النقدي فقط (8,000 - 6,000)
    }

    // يفحص مرتجعاً جزئياً على فاتورة آجلة بالكامل: يُخصم من الدين دون إخراج نقدية من الصندوق وتبقى الفاتورة Credit
    [Fact]
    public async Task Handle_WhenCreditOrderPartiallyReturnedWithinDebt_ShouldDeductFromDebtWithoutCashRefund()
    {
        // Arrange: فاتورة آجلة 10,000 (المدفوع 0)، إرجاع 4,000 -> خصم من الدين 4,000، كاش 0، الدين المتبقي 6,000
        var order = CreateOrder(totalAmountYer: 10_000m, paymentStatusId: PaymentStatusConsts.Credit);
        SetupOriginalOrder(order);
        SetupOriginalOrderDetails(CreateOrderDetail(detailId: 10, unitId: 1, productId: 50, qty: 10m, subTotalYer: 10_000m, piecesPerUnit: 1m));
        SetupPreviousAllocations(); // 0 مدفوع

        var addedReturns = CaptureAddedOrderReturns();
        var addedCashTxs = CaptureAddedCashTransactions();

        var command = CreateValidCommand() with
        {
            Items = new List<OrderReturnItemCommand> { new(10, QuantityReturned: 4m, DamagedQuantity: 0m, DefaultReasonId) }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        order.PaymentStatusId.Should().Be(PaymentStatusConsts.Credit); // لا يزال عليها دين 6,000
        addedReturns[0].RefundStatusId.Should().Be(PaymentStatusConsts.Credit);
        addedCashTxs.Should().BeEmpty(); // لم يخرج ريال واحد من الصندوق
    }

    // يفحص استرداد هللات التقريب عند إرجاع القطعة الأخيرة من سطر ذي كسور (100 ÷ 3) وتطابق صافي الفاتورة عند إرجاعها بالكامل
    [Fact]
    public async Task Handle_WhenFinalPieceWithFractionalPriceIsReturned_ShouldRecoverLostRoundingHalalas()
    {
        // Arrange:
        // فاتورة 100 ريال لـ 3 حبات. أُرجعت سابقاً حبتان بمبلغ 66.66 (33.33 × 2).
        // إرجاع الحبة الثالثة الأخيرة يجب أن يسترد 33.34 بالضبط (وليس 33.33) حتى لا تضيع هللة!
        SetupOriginalOrder(CreateOrder(totalAmountYer: 100m, paymentStatusId: PaymentStatusConsts.Paid));
        SetupOriginalOrderDetails(CreateOrderDetail(detailId: 10, unitId: 1, productId: 50, qty: 3m, subTotalYer: 100m, piecesPerUnit: 1m));
        SetupPreviousOrderReturns(new OrderReturn { ReturnId = 1, OrderId = DefaultOrderId, TotalRefundAmount = 66.66m, IsActive = true });
        SetupPreviousReturnItems(CreatePreviousReturnItem(detailId: 10, qtyReturned: 2m, subTotalRefundYer: 66.66m));
        SetupPreviousAllocations(CreateAllocation(100m));
        SetupPreviousCashRefunds(new CashTransaction
        {
            OrderReturnId = 1,
            AmountYer = 66.66m,
            IsActive = true,
            IsIncome = false,
            TransactionType = TransactionTypes.Refund,
            CashFlowDirection = CashFlowDirections.Out
        });
        SetupRounding100(enabled: true); // حتى مع تفعيل الجبر، اكتمال الفاتورة يسترد المتبقي الدقيق

        var addedReturns = CaptureAddedOrderReturns();
        var command = CreateValidCommand() with
        {
            Items = new List<OrderReturnItemCommand> { new(10, QuantityReturned: 1m, DamagedQuantity: 0m, DefaultReasonId) }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        addedReturns[0].TotalRefundAmount.Should().Be(33.34m);
        addedReturns[0].OrderReturnItems.First().SubTotalRefundYer.Should().Be(33.34m);
        addedReturns[0].RoundingAdjustmentYer.Should().Be(0m);
    }

    // يفحص تطبيق الجبر لأقرب 100 ريال على المرتجع الجزئي وتوثيق RoundingAdjustmentYer بدقة
    [Fact]
    public async Task Handle_WhenPartialReturnWithRounding100Enabled_ShouldApplyRoundingAndRecordAdjustment()
    {
        // Arrange: فاتورة 5,000 لـ 5 قطع (القطعة = 1,000)، لكن هنا قطعة بقيمة 1,240 من أصل 2,480 -> جبر للأسفل 1,200، فارق -40
        SetupOriginalOrder(CreateOrder(totalAmountYer: 2_480m, paymentStatusId: PaymentStatusConsts.Paid));
        SetupOriginalOrderDetails(CreateOrderDetail(detailId: 10, unitId: 1, productId: 50, qty: 2m, subTotalYer: 2_480m, piecesPerUnit: 1m));
        SetupPreviousAllocations(CreateAllocation(2_480m));
        SetupRounding100(enabled: true);

        var addedReturns = CaptureAddedOrderReturns();
        var command = CreateValidCommand() with
        {
            Items = new List<OrderReturnItemCommand> { new(10, QuantityReturned: 1m, DamagedQuantity: 0m, DefaultReasonId) }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        addedReturns[0].TotalRefundAmount.Should().Be(1_200m);
        addedReturns[0].RoundingAdjustmentYer.Should().Be(-40m);
    }

    // يفحص عدم إضافة أي رصيد للمخزون أو سجل InventoryLog عندما تكون كامل الكمية المرتجعة تالفة
    [Fact]
    public async Task Handle_WhenAllReturnedItemsAreDamaged_ShouldNotTouchInventoryBalanceOrAddInventoryLog()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Items = new List<OrderReturnItemCommand> { new(10, QuantityReturned: 2m, DamagedQuantity: 2m, DefaultReasonId) }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _inventoryBalanceRepoMock.Verify(
            r => r.GetListTrackedAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>()),
            Times.Never);
        _inventoryLogRepoMock.Verify(r => r.AddAsync(It.IsAny<InventoryLog>()), Times.Never);
    }

    #endregion

    #region 4. معالجة الاستثناءات وسباق التزامن (Concurrency Race)

    // يفحص التراجع وإرجاع خطأ 500 عند حدوث استثناء مفاجئ أثناء الحفظ دون وجود مرتجع متزامن
    [Fact]
    public async Task Handle_WhenUnexpectedExceptionOccurs_ShouldRollbackAndReturn500()
    {
        // Arrange
        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("SQL Error"));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(500);
        result.ErrorMessage.Should().Contain("SQL Error");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    // يفحص التعافي من سباق التزامن (Concurrency): عند حدوث استثناء ووجود مرتجع محفوظ بنفس IdempotencyKey يرجع رقمه بنجاح مع ملاحظة
    [Fact]
    public async Task Handle_WhenConcurrentIdempotencyExceptionOccurs_ShouldRollbackAndReturnExistingReturnNumberWithNote()
    {
        // Arrange
        _orderReturnRepoMock
            .SetupSequence(r => r.GetAsync(
                It.IsAny<Expression<Func<OrderReturn, bool>>>(),
                It.IsAny<Expression<Func<OrderReturn, string>>>()))
            .ReturnsAsync((string?)null)
            .ReturnsAsync("RET-0000555");

        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("UNIQUE KEY violation"));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("RET-0000555");
        result.WasAlreadyInRequestedState.Should().BeTrue();
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    #endregion

    #region Helpers & Builders (دوال مساعدة لتجهيز الـ Mocks والكيانات)

    private void SetupExistingReturnNumber(string? returnNumber) =>
        _orderReturnRepoMock
            .Setup(r => r.GetAsync(
                It.IsAny<Expression<Func<OrderReturn, bool>>>(),
                It.IsAny<Expression<Func<OrderReturn, string>>>()))
            .ReturnsAsync(returnNumber);

    private void SetupReasons(params InventoryReason[] reasons) =>
        SetupProjectedGetAll(_reasonRepoMock, reasons);

    private void SetupPeriods(params Period[] periods) =>
        SetupProjectedGet(_periodRepoMock, periods);

    private void SetupOriginalOrder(Order? order) =>
        _orderRepoMock
            .Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Order, bool>>>()))
            .ReturnsAsync(order);

    private void SetupOriginalOrderDetails(params OrderDetail[] details) =>
        SetupProjectedGetAll(_orderDetailRepoMock, details);

    private void SetupPreviousReturnItems(params OrderReturnItem[] items) =>
        SetupProjectedGetAll(_orderReturnItemRepoMock, items);

    private void SetupPreviousOrderReturns(params OrderReturn[] returns) =>
        SetupProjectedGetAll(_orderReturnRepoMock, returns);

    private void SetupPreviousAllocations(params PaymentAllocation[] allocations) =>
        SetupProjectedGetAll(_allocationRepoMock, allocations);

    private void SetupPreviousCashRefunds(params CashTransaction[] transactions) =>
        SetupProjectedGetAll(_cashTransRepoMock, transactions);

    private void SetupMainCashAccount(bool isActive, int accountTypeId) =>
        SetupProjectedGet(_financialAccountRepoMock, new[]
        {
            new FinancialAccount
            {
                AccountId = SystemAccountConsts.MainCashAccountId,
                IsActive = isActive,
                AccountTypeId = accountTypeId
            }
        });

    private void SetupDrawerBalance(decimal balanceYER) =>
          _financialAccountRepoMock
              .Setup(r => r.GetPeriodCashDrawerBalanceAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync(balanceYER);
    private void SetupInventoryBalances(params InventoryBalance[] balances) =>
        _inventoryBalanceRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>()))
            .ReturnsAsync((Expression<Func<InventoryBalance, bool>> pred) => balances.Where(pred.Compile()).ToList());

    private void SetupMaxReturnDays(int days) =>
        _settingsCacheMock
            .Setup(s => s.GetIntAsync(SettingKeys.MaxReturnDays, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(days);

    private void SetupRounding100(bool enabled) =>
        _settingsCacheMock
            .Setup(s => s.GetBoolAsync(SettingKeys.EnableRounding100, It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(enabled);

    private void SetupReturnSequence(string returnNumber) =>
        _sequenceGeneratorMock
            .Setup(s => s.GetNextReturnReceiptNumberAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(returnNumber);

    private List<OrderReturn> CaptureAddedOrderReturns()
    {
        var list = new List<OrderReturn>();
        _orderReturnRepoMock
            .Setup(r => r.AddAsync(It.IsAny<OrderReturn>()))
            .Callback<OrderReturn>(r => list.Add(r))
            .ReturnsAsync((OrderReturn r) => r);
        return list;
    }

    private List<InventoryLog> CaptureAddedInventoryLogs()
    {
        var list = new List<InventoryLog>();
        _inventoryLogRepoMock
            .Setup(r => r.AddAsync(It.IsAny<InventoryLog>()))
            .Callback<InventoryLog>(l => list.Add(l))
            .ReturnsAsync((InventoryLog l) => l);
        return list;
    }

    private List<CashTransaction> CaptureAddedCashTransactions()
    {
        var list = new List<CashTransaction>();
        _cashTransRepoMock
            .Setup(r => r.AddAsync(It.IsAny<CashTransaction>()))
            .Callback<CashTransaction>(c => list.Add(c))
            .ReturnsAsync((CashTransaction c) => c);
        return list;
    }

    // دوال عامة لإعادة استخدام محاكاة GetAsync و GetAllAsync (لأنواع Anonymous والعادية معاً)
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

    private Period CreatePeriod(int periodId, int openedByUserId, int locationId, bool isClosed = false, bool isActive = true) =>
        new()
        {
            PeriodId = periodId,
            OpenedByUserId = openedByUserId,
            IsClosed = isClosed,
            IsActive = isActive,
            Register = new Register { LocationId = locationId }
        };

    private Order CreateOrder(decimal totalAmountYer, int paymentStatusId = PaymentStatusConsts.Paid, DateTime? orderDate = null) =>
        new()
        {
            OrderId = DefaultOrderId,
            PeriodId = DefaultOriginalPeriodId,
            ReceiptNumber = "INV-0000100",
            TotalAmountYer = totalAmountYer,
            PaymentStatusId = paymentStatusId,
            OrderDate = orderDate ?? _fixedNow.AddDays(-1),
            IsActive = true
        };

    private static OrderDetail CreateOrderDetail(
        int detailId, int unitId, int productId, decimal qty, decimal subTotalYer,
        decimal piecesPerUnit = 1m, bool isReturnable = true) =>
        new()
        {
            OrderDetailId = detailId,
            OrderId = DefaultOrderId,
            UnitId = unitId,
            Quantity = qty,
            SubTotalBaseYer = subTotalYer,
            PiecesPerUnitSnapshot = piecesPerUnit,
            IsReturnableSnapshot = isReturnable,
            IsActive = true,
            Unit = new ProductUnit
            {
                UnitId = unitId,
                ProductId = productId,
                Product = new Product { Name = "منتج تجريبي" }
            }
        };

    private static OrderReturnItem CreatePreviousReturnItem(int detailId, decimal qtyReturned, decimal subTotalRefundYer) =>
        new()
        {
            OrderDetailId = detailId,
            QuantityReturned = qtyReturned,
            SubTotalRefundYer = subTotalRefundYer,
            IsActive = true,
            OrderDetail = new OrderDetail { OrderId = DefaultOrderId },
            Return = new OrderReturn { IsActive = true }
        };

    private static PaymentAllocation CreateAllocation(decimal allocatedAmount) =>
        new()
        {
            OrderID = DefaultOrderId,
            AllocatedAmount = allocatedAmount,
            IsActive = true,
            CashTransaction = new CashTransaction
            {
                IsActive = true,
                IsIncome = true,
                CashFlowDirection = CashFlowDirections.In,
                TransactionType = TransactionTypes.Receipt
            },
            PaymentBatch = new PaymentBatch { IsActive = true }
        };

    private static CreateOrderReturnCommand CreateValidCommand() =>
        new(
            IdempotencyKey: Guid.NewGuid(),
            OriginalOrderId: DefaultOrderId,
            PeriodId: DefaultCurrentPeriodId,
            Notes: "مرتجع",
            Items: new List<OrderReturnItemCommand>
            {
                new(OrderDetailId: 10, QuantityReturned: 2m, DamagedQuantity: 0m, ReasonTypeId: DefaultReasonId)
            });

    #endregion
}