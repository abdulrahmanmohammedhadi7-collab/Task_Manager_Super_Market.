using System.Collections;
using System.Linq.Expressions;
using Application.Features.Orders.OrderReturns.Commands.CancelOrderReturn;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Orders.OrderReturns.Commands.CancelOrderReturn;

public class CancelOrderReturnCommandHandlerTests
{
    private readonly Mock<IGenericRepository<OrderReturn>> _returnRepoMock;
    private readonly Mock<IGenericRepository<OrderReturnItem>> _returnItemRepoMock;
    private readonly Mock<IGenericRepository<Order>> _orderRepoMock;
    private readonly Mock<IGenericRepository<OrderDetail>> _orderDetailRepoMock;
    private readonly Mock<IGenericRepository<Period>> _periodRepoMock;
    private readonly Mock<IGenericRepository<InventoryBalance>> _inventoryBalanceRepoMock;
    private readonly Mock<IGenericRepository<InventoryLog>> _inventoryLogRepoMock;
    private readonly Mock<IGenericRepository<CashTransaction>> _cashRepoMock;
    private readonly Mock<IGenericRepository<PaymentAllocation>> _allocationRepoMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;

    private readonly CancelOrderReturnCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 25, 21, 0, 0);
    private const int DefaultUserId = 7;
    private const int DefaultReturnId = 50;
    private const int DefaultOrderId = 100;
    private const int DefaultPeriodId = 5;
    private const int DefaultLocationId = 3;

    public CancelOrderReturnCommandHandlerTests()
    {
        _returnRepoMock = new Mock<IGenericRepository<OrderReturn>>();
        _returnItemRepoMock = new Mock<IGenericRepository<OrderReturnItem>>();
        _orderRepoMock = new Mock<IGenericRepository<Order>>();
        _orderDetailRepoMock = new Mock<IGenericRepository<OrderDetail>>();
        _periodRepoMock = new Mock<IGenericRepository<Period>>();
        _inventoryBalanceRepoMock = new Mock<IGenericRepository<InventoryBalance>>();
        _inventoryLogRepoMock = new Mock<IGenericRepository<InventoryLog>>();
        _cashRepoMock = new Mock<IGenericRepository<CashTransaction>>();
        _allocationRepoMock = new Mock<IGenericRepository<PaymentAllocation>>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        // تجهيز المسار السعيد الافتراضي
        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        SetupOrderReturn(CreateActiveReturn());
        SetupPeriods(CreateOpenPeriod());
        SetupReturnItems(CreateReturnItem(detailId: 10, qtyReturned: 3m, damagedQty: 1m)); // السليم = 2
        SetupOrderDetails(CreateOrderDetail(detailId: 10, unitId: 1, productId: 50, piecesPerUnit: 6m)); // 2 × 6 = 12 حبة
        SetupInventoryBalances(new InventoryBalance { LocationId = DefaultLocationId, ProductId = 50, Quantity = 20m });
        SetupLinkedRefunds();
        SetupOriginalOrder(CreateOriginalOrder(totalAmountYer: 10_000m, paymentStatusId: PaymentStatusConsts.Paid));
        SetupOtherReturns();
        SetupActiveAllocations();
        SetupOtherCashRefunds();

        _sut = new CancelOrderReturnCommandHandler(
            _returnRepoMock.Object,
            _returnItemRepoMock.Object,
            _orderRepoMock.Object,
            _orderDetailRepoMock.Object,
            _periodRepoMock.Object,
            _inventoryBalanceRepoMock.Object,
            _inventoryLogRepoMock.Object,
            _cashRepoMock.Object,
            _allocationRepoMock.Object,
            _dateTimeMock.Object,
            _userMock.Object,
            _unitOfWorkMock.Object);
    }

    #region 1. حالات الرفض وشروط الحماية

    // يفحص رفض الإلغاء برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure(int userId)
    {
        // Arrange
        _userMock.Setup(u => u.UserId).Returns(userId);

        // Act
        var result = await _sut.Handle(new CancelOrderReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
    }

    // يفحص إرجاع 404 إذا لم يوجد إيصال المرتجع المطلوب
    [Fact]
    public async Task Handle_WhenOrderReturnNotFound_ShouldReturn404Failure()
    {
        // Arrange
        SetupOrderReturn(null);

        // Act
        var result = await _sut.Handle(new CancelOrderReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }

    // يفحص إرجاع 409 إذا كان إيصال المرتجع ملغى مسبقاً
    [Fact]
    public async Task Handle_WhenOrderReturnIsAlreadyCancelled_ShouldReturn409Failure()
    {
        // Arrange
        SetupOrderReturn(CreateActiveReturn(isActive: false));

        // Act
        var result = await _sut.Handle(new CancelOrderReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("ملغى مسبقاً");
    }

    // يفحص رفض الإلغاء برمز 400 إذا لم توجد الوردية أو كانت معطّلة
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_WhenPeriodNotFoundOrInactive_ShouldReturn400Failure(bool existsButInactive)
    {
        // Arrange
        if (existsButInactive) SetupPeriods(CreateOpenPeriod(isActive: false));
        else SetupPeriods();

        // Act
        var result = await _sut.Handle(new CancelOrderReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
    }

    // يفحص منع إلغاء المرتجع برمز 409 بعد إغلاق ورديته وجرد الصندوق
    [Fact]
    public async Task Handle_WhenPeriodIsClosed_ShouldReturn409Failure()
    {
        // Arrange
        SetupPeriods(CreateOpenPeriod(isClosed: true));

        // Act
        var result = await _sut.Handle(new CancelOrderReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("بعد إغلاق ورديته");
    }

    // يفحص منع الإلغاء برمز 400 إذا كان الفرع المرتبط بالمرتجع معطّلاً
    [Fact]
    public async Task Handle_WhenLocationIsInactive_ShouldReturn400Failure()
    {
        // Arrange
        SetupPeriods(CreateOpenPeriod(isLocationActive: false));

        // Act
        var result = await _sut.Handle(new CancelOrderReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("الفرع المرتبط به معطّل");
    }

    // يفحص رفض الإلغاء برمز 400 إذا لم يحتوِ إيصال المرتجع على أصناف فعالة لعكسها
    [Fact]
    public async Task Handle_WhenReturnHasNoActiveItems_ShouldReturn400Failure()
    {
        // Arrange
        SetupReturnItems();

        // Act
        var result = await _sut.Handle(new CancelOrderReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
    }

    // يفحص رفض الإلغاء قبل فتح الترانزاكشن إذا فُقدت بيانات سطر الفاتورة الأصلية في detailsDict
    [Fact]
    public async Task Handle_WhenOriginalOrderDetailInfoIsMissing_ShouldReturn400WithoutOpeningTransaction()
    {
        // Arrange
        SetupOrderDetails();

        // Act
        var result = await _sut.Handle(new CancelOrderReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص التراجع ومنع الإلغاء برمز 409 إذا كانت البضاعة السليمة المرتجعة قد أُعيد بيعها ولم يعد رصيد المعرض يكفي لسحبها
    [Fact]
    public async Task Handle_WhenBranchInventoryIsInsufficientToReverseGoodQty_ShouldRollbackAndReturn409()
    {
        // Arrange: المطلوب سحبه 12 حبة، بينما المتاح في المعرض 5 حبات فقط
        var balance = new InventoryBalance { LocationId = DefaultLocationId, ProductId = 50, Quantity = 5m };
        SetupInventoryBalances(balance);

        // Act
        var result = await _sut.Handle(new CancelOrderReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("أُعيد بيعه من المعرض").And.Contain("5").And.Contain("12");
        balance.Quantity.Should().Be(5m); // لم يتأثر الرصيد

        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region 2. المسار السعيد، إعادة تقييم حالة الفاتورة الأصلية، والحالات الحدية

    // يفحص المسار السعيد الكامل: سحب السليم فقط (12 حبة)، توثيق InventoryLog سالب (ReturnOut)، تعطيل المرتجع وسطوره وسند الصرف، وإعادة حالة الفاتورة الأصلية إلى Credit
    [Fact]
    public async Task Handle_WhenValidReturnCancelled_ShouldDeductOnlyGoodQtyDeactivateAllAndRevertOriginalOrderToCredit()
    {
        // Arrange:
        // المرتجع فيه 3 كراتين (1 تالف + 2 سليم) × 6 = 12 حبة سليمة تُسحب من رصيد 20 -> يتبقى 8
        // الفاتورة الأصلية 10,000 ولم يُدفع منها شيء (كانت Paid بسبب المرتجع) -> بعد إلغائه يجب أن تعود Credit
        var orderReturn = CreateActiveReturn(notes: "مرتجع قديم");
        var returnItem = CreateReturnItem(detailId: 10, qtyReturned: 3m, damagedQty: 1m);
        var balance = new InventoryBalance { LocationId = DefaultLocationId, ProductId = 50, Quantity = 20m };
        var linkedRefund = new CashTransaction { OrderReturnId = DefaultReturnId, AmountYer = 1_500m, IsActive = true };
        var originalOrder = CreateOriginalOrder(totalAmountYer: 10_000m, paymentStatusId: PaymentStatusConsts.Paid);

        SetupOrderReturn(orderReturn);
        SetupReturnItems(returnItem);
        SetupInventoryBalances(balance);
        SetupLinkedRefunds(linkedRefund);
        SetupOriginalOrder(originalOrder);
        SetupActiveAllocations(); // 0 مدفوع

        var addedLogs = CaptureAddedLogs();

        // Act
        var result = await _sut.Handle(new CancelOrderReturnCommand(DefaultReturnId, Reason: "خطأ كاشير"), CancellationToken.None);

        // Assert: النتيجة
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);

        // Assert: خصم الكمية السليمة فقط وتوثيق InventoryLog سالب
        balance.Quantity.Should().Be(8m); // 20 - 12
        addedLogs.Should().ContainSingle();
        addedLogs[0].ChangeQuantity.Should().Be(-12m);
        addedLogs[0].BalanceAfterChange.Should().Be(8m);
        addedLogs[0].ReasonTypeId.Should().Be(InventoryReasonConsts.ReturnOut);
        addedLogs[0].ReturnId.Should().Be(DefaultReturnId);

        // Assert: تعطيل السطور وسند الصرف ورأس المرتجع وتوثيق السبب
        returnItem.IsActive.Should().BeFalse();
        returnItem.DeactivatedByUserId.Should().Be(DefaultUserId);
        linkedRefund.IsActive.Should().BeFalse();
        orderReturn.IsActive.Should().BeFalse();
        orderReturn.Notes.Should().Be("مرتجع قديم | [إلغاء المرتجع]: خطأ كاشير");

        // Assert: عودة الفاتورة الأصلية إلى Credit
        originalOrder.PaymentStatusId.Should().Be(PaymentStatusConsts.Credit);
        originalOrder.LastModified.Should().Be(_fixedNow);

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص إعادة تقييم الفاتورة الأصلية من Paid إلى Partial عند وجود دفعة جزئية سابقة لا تغطي كامل صافي الفاتورة بعد الإلغاء
    [Fact]
    public async Task Handle_WhenOrderHasPartialPayment_ShouldRevertOriginalOrderStatusFromPaidToPartial()
    {
        // Arrange: فاتورة 10,000، دُفع منها سابقاً 4,000، بعد إلغاء المرتجع يصبح المتبقي 6,000 -> Partial
        var originalOrder = CreateOriginalOrder(totalAmountYer: 10_000m, paymentStatusId: PaymentStatusConsts.Paid);
        SetupOriginalOrder(originalOrder);
        SetupActiveAllocations(CreateAllocation(4_000m));

        // Act
        var result = await _sut.Handle(new CancelOrderReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        originalOrder.PaymentStatusId.Should().Be(PaymentStatusConsts.Partial);
    }

    // يفحص دقة الحساب عند وجود مرتجع آخر فعال على نفس الفاتورة (احتساب otherActiveReturns و otherCashRefunds) وبقاء الفاتورة Paid
    [Fact]
    public async Task Handle_WhenAnotherActiveReturnExistsOnSameOrder_ShouldKeepOriginalOrderStatusPaid()
    {
        // Arrange:
        // فاتورة 10,000 مدفوعة كاش بالكامل (10,000).
        // يوجد مرتجع آخر فعال (ReturnId = 51) بمبلغ 3,000 ومصروف كاش 3,000.
        // صافي الفاتورة بعد إلغاء مرتجع اليوم = 10,000 - 3,000 = 7,000، وصافي المدفوع = 10,000 - 3,000 = 7,000 -> تبقى Paid!
        var originalOrder = CreateOriginalOrder(totalAmountYer: 10_000m, paymentStatusId: PaymentStatusConsts.Paid);
        SetupOriginalOrder(originalOrder);
        SetupOtherReturns(new OrderReturn { ReturnId = 51, OrderId = DefaultOrderId, TotalRefundAmount = 3_000m, IsActive = true });
        SetupActiveAllocations(CreateAllocation(10_000m));
        SetupOtherCashRefunds(new CashTransaction
        {
            OrderReturnId = 51,
            AmountYer = 3_000m,
            IsActive = true,
            IsIncome = false,
            CashFlowDirection = CashFlowDirections.Out,
            TransactionType = TransactionTypes.Refund
        });

        // Act
        var result = await _sut.Handle(new CancelOrderReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        originalOrder.PaymentStatusId.Should().Be(PaymentStatusConsts.Paid);
    }

    // يفحص عدم لمس رصيد المخزون أو إضافة InventoryLog إذا كانت كل الأصناف في المرتجع الملغى تالفة (لم تدخل المخزن أصلاً)
    [Fact]
    public async Task Handle_WhenAllReturnedItemsWereDamaged_ShouldNotTouchInventoryBalanceOrAddInventoryLog()
    {
        // Arrange: كل الكمية (3) تالفة (3) -> GoodBaseQty = 0
        SetupReturnItems(CreateReturnItem(detailId: 10, qtyReturned: 3m, damagedQty: 3m));

        // Act
        var result = await _sut.Handle(new CancelOrderReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _inventoryBalanceRepoMock.Verify(
            r => r.GetListTrackedAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>()),
            Times.Never);
        _inventoryLogRepoMock.Verify(r => r.AddAsync(It.IsAny<InventoryLog>()), Times.Never);
    }

    // يفحص قص الملاحظات بأمان عند 1000 حرف لمنع خطأ SQL Truncation عند دمج ملاحظة طويلة مع سبب إلغاء طويل
    [Fact]
    public async Task Handle_WhenCombinedNotesExceed1000Chars_ShouldSafelyTruncateTo1000Chars()
    {
        // Arrange
        var orderReturn = CreateActiveReturn(notes: new string('م', 800));
        SetupOrderReturn(orderReturn);

        // Act
        var result = await _sut.Handle(new CancelOrderReturnCommand(DefaultReturnId, Reason: new string('س', 400)), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        orderReturn.Notes!.Length.Should().Be(1000);
    }

    // يفحص عمل Rollback وإرجاع خطأ 500 عند حدوث استثناء مفاجئ أثناء الترانزاكشن
    [Fact]
    public async Task Handle_WhenExceptionOccursInsideTransaction_ShouldRollbackAndReturn500()
    {
        // Arrange
        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("SQL Timeout"));

        // Act
        var result = await _sut.Handle(new CancelOrderReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(500);
        result.ErrorMessage.Should().Contain("SQL Timeout");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    #endregion

    #region Helpers & Builders

    private void SetupOrderReturn(OrderReturn? orderReturn) =>
        _returnRepoMock
            .Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<OrderReturn, bool>>>()))
            .ReturnsAsync(orderReturn);

    private void SetupOtherReturns(params OrderReturn[] returns) =>
        SetupProjectedGetAll(_returnRepoMock, returns);

    private void SetupPeriods(params Period[] periods) =>
        SetupProjectedGet(_periodRepoMock, periods);

    private void SetupReturnItems(params OrderReturnItem[] items) =>
        _returnItemRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<OrderReturnItem, bool>>>()))
            .ReturnsAsync(items.ToList());

    private void SetupOrderDetails(params OrderDetail[] details) =>
        SetupProjectedGetAll(_orderDetailRepoMock, details);

    private void SetupInventoryBalances(params InventoryBalance[] balances) =>
        _inventoryBalanceRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>()))
            .ReturnsAsync(balances.ToList());

    private void SetupLinkedRefunds(params CashTransaction[] transactions) =>
        _cashRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>()))
            .ReturnsAsync(transactions.ToList());

    private void SetupOtherCashRefunds(params CashTransaction[] transactions) =>
        SetupProjectedGetAll(_cashRepoMock, transactions);

    private void SetupOriginalOrder(Order? order) =>
        _orderRepoMock
            .Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Order, bool>>>()))
            .ReturnsAsync(order);

    private void SetupActiveAllocations(params PaymentAllocation[] allocations) =>
        SetupProjectedGetAll(_allocationRepoMock, allocations);

    private List<InventoryLog> CaptureAddedLogs()
    {
        var logs = new List<InventoryLog>();
        _inventoryLogRepoMock
            .Setup(r => r.AddAsync(It.IsAny<InventoryLog>()))
            .Callback<InventoryLog>(l => logs.Add(l))
            .ReturnsAsync((InventoryLog l) => l);
        return logs;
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

    private static OrderReturn CreateActiveReturn(bool isActive = true, string? notes = null) =>
        new()
        {
            ReturnId = DefaultReturnId,
            OrderId = DefaultOrderId,
            PeriodId = DefaultPeriodId,
            ReturnNumber = "RET-0000050",
            TotalRefundAmount = 1_500m,
            IsActive = isActive,
            Notes = notes
        };

    private static Period CreateOpenPeriod(bool isClosed = false, bool isActive = true, bool isLocationActive = true) =>
        new()
        {
            PeriodId = DefaultPeriodId,
            IsClosed = isClosed,
            IsActive = isActive,
            Register = new Register
            {
                LocationId = DefaultLocationId,
                Location = new Location { IsActive = isLocationActive }
            }
        };

    private static OrderReturnItem CreateReturnItem(int detailId, decimal qtyReturned, decimal damagedQty) =>
        new()
        {
            ReturnId = DefaultReturnId,
            OrderDetailId = detailId,
            QuantityReturned = qtyReturned,
            DamagedQuantity = damagedQty,
            IsActive = true
        };

    private static OrderDetail CreateOrderDetail(int detailId, int unitId, int productId, decimal piecesPerUnit) =>
        new()
        {
            OrderDetailId = detailId,
            UnitId = unitId,
            PiecesPerUnitSnapshot = piecesPerUnit,
            Unit = new ProductUnit
            {
                UnitId = unitId,
                ProductId = productId,
                Product = new Product { Name = "منتج تجريبي" }
            }
        };

    private static Order CreateOriginalOrder(decimal totalAmountYer, int paymentStatusId) =>
        new()
        {
            OrderId = DefaultOrderId,
            TotalAmountYer = totalAmountYer,
            PaymentStatusId = paymentStatusId,
            IsActive = true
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

    #endregion
}