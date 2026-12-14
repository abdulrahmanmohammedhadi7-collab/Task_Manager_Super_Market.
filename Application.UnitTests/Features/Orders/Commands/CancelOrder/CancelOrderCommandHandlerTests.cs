using System.Collections;
using System.Linq.Expressions;
using Application.Features.Orders.Commands.CancelOrder;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Orders.Commands.CancelOrder;

public class CancelOrderCommandHandlerTests
{
    private readonly Mock<IGenericRepository<Order>> _orderRepoMock;
    private readonly Mock<IGenericRepository<OrderDetail>> _orderDetailRepoMock;
    private readonly Mock<IGenericRepository<OrderReturn>> _orderReturnRepoMock;
    private readonly Mock<IGenericRepository<Period>> _periodRepoMock;
    private readonly Mock<IGenericRepository<ProductUnit>> _unitRepoMock;
    private readonly Mock<IGenericRepository<InventoryBalance>> _inventoryBalanceRepoMock;
    private readonly Mock<IGenericRepository<InventoryLog>> _inventoryLogRepoMock;
    private readonly Mock<IGenericRepository<PaymentAllocation>> _allocationRepoMock;
    private readonly Mock<IGenericRepository<CashTransaction>> _cashRepoMock;
    private readonly Mock<IGenericRepository<PaymentBatch>> _batchRepoMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;

    private readonly CancelOrderCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 25, 20, 0, 0);
    private const int DefaultUserId = 7;
    private const int DefaultOrderId = 100;
    private const int DefaultPeriodId = 5;
    private const int DefaultLocationId = 3;

    public CancelOrderCommandHandlerTests()
    {
        _orderRepoMock = new Mock<IGenericRepository<Order>>();
        _orderDetailRepoMock = new Mock<IGenericRepository<OrderDetail>>();
        _orderReturnRepoMock = new Mock<IGenericRepository<OrderReturn>>();
        _periodRepoMock = new Mock<IGenericRepository<Period>>();
        _unitRepoMock = new Mock<IGenericRepository<ProductUnit>>();
        _inventoryBalanceRepoMock = new Mock<IGenericRepository<InventoryBalance>>();
        _inventoryLogRepoMock = new Mock<IGenericRepository<InventoryLog>>();
        _allocationRepoMock = new Mock<IGenericRepository<PaymentAllocation>>();
        _cashRepoMock = new Mock<IGenericRepository<CashTransaction>>();
        _batchRepoMock = new Mock<IGenericRepository<PaymentBatch>>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        // تجهيز المسار السعيد الافتراضي
        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        SetupOrder(CreateActiveOrder());
        SetupPeriods(CreateOpenPeriod());
        SetupHasActiveReturns(false);
        SetupHasSubsequentReceipts(false);
        SetupOrderDetails(CreateActiveDetail(unitId: 1, qty: 2m, piecesPerUnit: 3m));
        SetupProductUnits(new ProductUnit { UnitId = 1, ProductId = 10 });
        SetupInventoryBalances(new InventoryBalance { LocationId = DefaultLocationId, ProductId = 10, Quantity = 14m });
        SetupAllocations();
        SetupCashTransactions();
        SetupPaymentBatches();

        _sut = new CancelOrderCommandHandler(
            _orderRepoMock.Object,
            _orderDetailRepoMock.Object,
            _orderReturnRepoMock.Object,
            _periodRepoMock.Object,
            _unitRepoMock.Object,
            _inventoryBalanceRepoMock.Object,
            _inventoryLogRepoMock.Object,
            _allocationRepoMock.Object,
            _cashRepoMock.Object,
            _batchRepoMock.Object,
            _dateTimeMock.Object,
            _userMock.Object,
            _unitOfWorkMock.Object);
    }

    #region 1. حالات الرفض وفحص شروط الأمان والمحاسبة

    // يفحص رفض الإلغاء برمز 401 إذا كان معرف المستخدم الحالي صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure(int userId)
    {
        // Arrange
        _userMock.Setup(u => u.UserId).Returns(userId);

        // Act
        var result = await _sut.Handle(new CancelOrderCommand(DefaultOrderId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
        _orderRepoMock.Verify(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Order, bool>>>()), Times.Never);
    }

    // يفحص إرجاع 404 إذا لم تكن فاتورة المبيعات المطلوبة موجودة في قاعدة البيانات
    [Fact]
    public async Task Handle_WhenOrderDoesNotExist_ShouldReturn404Failure()
    {
        // Arrange
        SetupOrder(null);

        // Act
        var result = await _sut.Handle(new CancelOrderCommand(DefaultOrderId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }

    // يفحص إرجاع 409 (تعارض) إذا كانت فاتورة المبيعات ملغاة مسبقاً
    [Fact]
    public async Task Handle_WhenOrderIsAlreadyCancelled_ShouldReturn409Failure()
    {
        // Arrange
        SetupOrder(CreateActiveOrder(isActive: false));

        // Act
        var result = await _sut.Handle(new CancelOrderCommand(DefaultOrderId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("ملغاة مسبقاً");
    }

    // يفحص رفض الإلغاء برمز 400 إذا لم توجد بيانات الوردية أو كانت الوردية معطّلة
    [Theory]
    [InlineData(false)] // غير موجودة
    [InlineData(true)]  // موجودة لكنها معطلة (IsActive = false)
    public async Task Handle_WhenPeriodNotFoundOrInactive_ShouldReturn400Failure(bool existsButInactive)
    {
        // Arrange
        if (existsButInactive)
            SetupPeriods(CreateOpenPeriod(isActive: false));
        else
            SetupPeriods();

        // Act
        var result = await _sut.Handle(new CancelOrderCommand(DefaultOrderId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
    }

    // يفحص منع إلغاء الفاتورة برمز 409 بعد إغلاق ورديتها وجرد الصندوق وتوجيه المستخدم لاستخدام المرتجع
    [Fact]
    public async Task Handle_WhenPeriodIsClosed_ShouldReturn409Failure()
    {
        // Arrange
        SetupPeriods(CreateOpenPeriod(isClosed: true));

        // Act
        var result = await _sut.Handle(new CancelOrderCommand(DefaultOrderId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("بعد إغلاق ورديتها");
    }

    // يفحص منع الإلغاء برمز 400 إذا كان الفرع المرتبط بالوردية معطّلاً
    [Fact]
    public async Task Handle_WhenLocationIsInactive_ShouldReturn400Failure()
    {
        // Arrange
        SetupPeriods(CreateOpenPeriod(isLocationActive: false));

        // Act
        var result = await _sut.Handle(new CancelOrderCommand(DefaultOrderId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("الفرع المرتبط بها معطّل");
    }

    // يفحص منع إلغاء الفاتورة برمز 409 لوجود مرتجعات مبيعات فعالة مرتبطة بها
    [Fact]
    public async Task Handle_WhenActiveReturnsExist_ShouldReturn409Failure()
    {
        // Arrange
        SetupHasActiveReturns(true);

        // Act
        var result = await _sut.Handle(new CancelOrderCommand(DefaultOrderId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("مرتجعات مبيعات فعالة");
    }

    // يفحص منع إلغاء الفاتورة برمز 409 لوجود سندات قبض لاحقة مخصصة لسدادها
    [Fact]
    public async Task Handle_WhenSubsequentReceiptsExist_ShouldReturn409Failure()
    {
        // Arrange
        SetupHasSubsequentReceipts(true);

        // Act
        var result = await _sut.Handle(new CancelOrderCommand(DefaultOrderId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("سندات قبض لاحقة");
    }

    // يفحص رفض الإلغاء برمز 400 إذا لم تحتوي الفاتورة على أي أصناف فعالة لعكسها
    [Fact]
    public async Task Handle_WhenOrderHasNoActiveDetails_ShouldReturn400Failure()
    {
        // Arrange
        SetupOrderDetails();

        // Act
        var result = await _sut.Handle(new CancelOrderCommand(DefaultOrderId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("لا تحتوي على أصناف فعالة");
    }

    // يفحص رفض الإلغاء قبل فتح الترانزاكشن إذا فُقدت بيانات وحدة أحد الأصناف في جدول الوحدات
    [Fact]
    public async Task Handle_WhenProductUnitMappingIsMissing_ShouldReturn400WithoutOpeningTransaction()
    {
        // Arrange: الفاتورة فيها UnitId = 1 لكن جدول الوحدات لم يرجعه
        SetupProductUnits();

        // Act
        var result = await _sut.Handle(new CancelOrderCommand(DefaultOrderId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("1");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region 2. المسار السعيد، الحالات الحدية، ومعالجة الاستثناءات

    // يفحص المسار السعيد الكامل: إعادة المخزون للرصيد الموجود، توثيق InventoryLog موجب، تعطيل التفاصيل والتخصيصات والسندات والحزمة ورأس الفاتورة، وتوثيق سبب الإلغاء واعتماد Commit
    [Fact]
    public async Task Handle_WhenValidOrderWithExistingBalanceAndPayments_ShouldRestoreInventoryDeactivateAllRelatedRecordsAndCommit()
    {
        // Arrange
        var order = CreateActiveOrder(notes: "ملاحظة قديمة");
        var detail = CreateActiveDetail(unitId: 1, qty: 2m, piecesPerUnit: 3m); // 6 حبات
        var balance = new InventoryBalance { LocationId = DefaultLocationId, ProductId = 10, Quantity = 14m };
        var allocation = new PaymentAllocation { OrderID = DefaultOrderId, IsActive = true };
        var cashReceipt = new CashTransaction { OrderId = DefaultOrderId, PaymentBatchId = 50, IsActive = true };
        var cashChange = new CashTransaction { OrderId = DefaultOrderId, PaymentBatchId = 50, IsActive = true };
        var batch = new PaymentBatch { PaymentBatchID = 50, IsActive = true };

        SetupOrder(order);
        SetupOrderDetails(detail);
        SetupInventoryBalances(balance);
        SetupAllocations(allocation);
        SetupCashTransactions(cashReceipt, cashChange);
        SetupPaymentBatches(batch);

        var addedLogs = CaptureAddedLogs();

        // Act
        var result = await _sut.Handle(new CancelOrderCommand(DefaultOrderId, Reason: "  العميل ألغى الطلب  "), CancellationToken.None);

        // Assert: النتيجة
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeTrue();
        result.StatusCode.Should().Be(200);

        // Assert: إعادة المخزون وسجل الدخول العكسي
        balance.Quantity.Should().Be(20m); // 14 + 6
        balance.LastModified.Should().Be(_fixedNow);
        balance.UserModified.Should().Be(DefaultUserId);

        addedLogs.Should().ContainSingle();
        addedLogs[0].ChangeQuantity.Should().Be(6m);
        addedLogs[0].BalanceAfterChange.Should().Be(20m);
        addedLogs[0].ReasonTypeId.Should().Be(InventoryReasonConsts.ReturnIn);
        addedLogs[0].OrderId.Should().Be(DefaultOrderId);
        addedLogs[0].LocationId.Should().Be(DefaultLocationId);
        addedLogs[0].LogDate.Should().Be(_fixedNow);

        // Assert: التعطيل المنطقي لكل الكيانات المرتبطة
        detail.IsActive.Should().BeFalse();
        detail.DeactivatedByUserId.Should().Be(DefaultUserId);
        detail.DeactivatedDate.Should().Be(_fixedNow);

        allocation.IsActive.Should().BeFalse();
        allocation.DeactivatedByUserID.Should().Be(DefaultUserId);

        cashReceipt.IsActive.Should().BeFalse();
        cashChange.IsActive.Should().BeFalse();
        cashReceipt.DeactivatedByUserId.Should().Be(DefaultUserId);

        batch.IsActive.Should().BeFalse();
        batch.DeactivatedByUserID.Should().Be(DefaultUserId);

        // Assert: تعطيل رأس الفاتورة ودمج سبب الإلغاء
        order.IsActive.Should().BeFalse();
        order.DeactivatedByUserId.Should().Be(DefaultUserId);
        order.DeactivatedDate.Should().Be(_fixedNow);
        order.Notes.Should().Be("ملاحظة قديمة | [إلغاء فاتورة المبيعات]: العميل ألغى الطلب");

        // Assert: الترانزاكشن
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص إنشاء سجل InventoryBalance جديد وإضافته للفرع إذا لم يكن للمنتج رصيد مسجل مسبقاً
    [Fact]
    public async Task Handle_WhenInventoryBalanceDoesNotExistInBranch_ShouldCreateNewBalanceAndLog()
    {
        // Arrange: لا يوجد رصيد مسبق في الفرع للمنتج 10
        SetupInventoryBalances();
        var addedBalances = new List<InventoryBalance>();
        _inventoryBalanceRepoMock
            .Setup(r => r.AddAsync(It.IsAny<InventoryBalance>()))
            .Callback<InventoryBalance>(b => addedBalances.Add(b))
            .ReturnsAsync((InventoryBalance b) => b);

        var addedLogs = CaptureAddedLogs();

        // Act
        var result = await _sut.Handle(new CancelOrderCommand(DefaultOrderId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        addedBalances.Should().ContainSingle();
        addedBalances[0].LocationId.Should().Be(DefaultLocationId);
        addedBalances[0].ProductId.Should().Be(10);
        addedBalances[0].Quantity.Should().Be(6m);
        addedBalances[0].CreatedBy.Should().Be(DefaultUserId);

        addedLogs.Should().ContainSingle();
        addedLogs[0].BalanceAfterChange.Should().Be(6m);
    }

    // يفحص نجاح إلغاء فاتورة آجلة بالكامل (بدون حركات صندوق أو حزم دفع) وعدم استدعاء مستودع الحزم
    [Fact]
    public async Task Handle_WhenFullCreditOrderWithNoCashTransactions_ShouldSucceedWithoutQueryingPaymentBatches()
    {
        // Arrange: لا توجد حركات صندوق ولا تخصيصات
        SetupAllocations();
        SetupCashTransactions();

        // Act
        var result = await _sut.Handle(new CancelOrderCommand(DefaultOrderId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _batchRepoMock.Verify(
            r => r.GetListTrackedAsync(It.IsAny<Expression<Func<PaymentBatch, bool>>>()),
            Times.Never);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص حماية الملاحظات من تجاوز 1000 حرف (SQL Truncation) عند دمج ملاحظة قديمة طويلة مع سبب إلغاء طويل
    [Fact]
    public async Task Handle_WhenCombinedNotesExceed1000Chars_ShouldSafelyTruncateTo1000Chars()
    {
        // Arrange
        var order = CreateActiveOrder(notes: new string('ن', 800));
        SetupOrder(order);
        var longReason = new string('س', 400);

        // Act
        var result = await _sut.Handle(new CancelOrderCommand(DefaultOrderId, Reason: longReason), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        order.Notes.Should().NotBeNull();
        order.Notes!.Length.Should().Be(1000);
    }

    // يفحص عدم تعديل ملاحظات الفاتورة الأصلية إذا كان سبب الإلغاء فارغاً أو null
    [Fact]
    public async Task Handle_WhenReasonIsNullOrWhitespace_ShouldPreserveOriginalOrderNotes()
    {
        // Arrange
        var order = CreateActiveOrder(notes: "ملاحظة أصلية");
        SetupOrder(order);

        // Act
        var result = await _sut.Handle(new CancelOrderCommand(DefaultOrderId, Reason: "   "), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        order.Notes.Should().Be("ملاحظة أصلية");
    }

    // يفحص عمل Rollback وإرجاع خطأ 500 عند حدوث استثناء مفاجئ داخل الترانزاكشن وعدم استدعاء Commit
    [Fact]
    public async Task Handle_WhenExceptionOccursInsideTransaction_ShouldRollbackAndReturn500()
    {
        // Arrange
        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("DB Deadlock"));

        // Act
        var result = await _sut.Handle(new CancelOrderCommand(DefaultOrderId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(500);
        result.ErrorMessage.Should().Contain("DB Deadlock");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    #endregion

    #region Helpers & Builders (دوال مساعدة لتجهيز الـ Mocks والكيانات)

    private void SetupOrder(Order? order) =>
        _orderRepoMock
            .Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Order, bool>>>()))
            .ReturnsAsync(order);

    private void SetupPeriods(params Period[] periods)
    {
        _periodRepoMock
            .Setup(r => r.GetAsync(
                It.IsAny<Expression<Func<Period, bool>>>(),
                It.IsAny<Expression<Func<Period, It.IsAnyType>>>()))
            .Returns(new InvocationFunc(invocation => InvokeProjectedGetAsync(invocation, periods)));
    }

    private void SetupProductUnits(params ProductUnit[] units)
    {
        _unitRepoMock
            .Setup(r => r.GetAllAsync(
                It.IsAny<Expression<Func<ProductUnit, It.IsAnyType>>>(),
                It.IsAny<Expression<Func<ProductUnit, bool>>?>(),
                It.IsAny<Func<IQueryable<ProductUnit>, IOrderedQueryable<ProductUnit>>?>()))
            .Returns(new InvocationFunc(invocation => InvokeProjectedGetAllAsync(invocation, units)));
    }

    private void SetupHasActiveReturns(bool hasReturns) =>
        _orderReturnRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<OrderReturn, bool>>>()))
            .ReturnsAsync(hasReturns);

    private void SetupHasSubsequentReceipts(bool hasReceipts) =>
        _allocationRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PaymentAllocation, bool>>>()))
            .ReturnsAsync(hasReceipts);

    private void SetupOrderDetails(params OrderDetail[] details) =>
        _orderDetailRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<OrderDetail, bool>>>()))
            .ReturnsAsync(details.ToList());

    private void SetupInventoryBalances(params InventoryBalance[] balances) =>
        _inventoryBalanceRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>()))
            .ReturnsAsync(balances.ToList());

    private void SetupAllocations(params PaymentAllocation[] allocations) =>
        _allocationRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<PaymentAllocation, bool>>>()))
            .ReturnsAsync(allocations.ToList());

    private void SetupCashTransactions(params CashTransaction[] transactions) =>
        _cashRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>()))
            .ReturnsAsync(transactions.ToList());

    private void SetupPaymentBatches(params PaymentBatch[] batches) =>
        _batchRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<PaymentBatch, bool>>>()))
            .ReturnsAsync(batches.ToList());

    private List<InventoryLog> CaptureAddedLogs()
    {
        var logs = new List<InventoryLog>();
        _inventoryLogRepoMock
            .Setup(r => r.AddAsync(It.IsAny<InventoryLog>()))
            .Callback<InventoryLog>(l => logs.Add(l))
            .ReturnsAsync((InventoryLog l) => l);
        return logs;
    }

    // محاكاة GetAsync مع Anonymous Type
    private static object InvokeProjectedGetAsync<TEntity>(IInvocation invocation, IEnumerable<TEntity> source)
        where TEntity : class
    {
        var predicate = ((Expression<Func<TEntity, bool>>)invocation.Arguments[0]).Compile();
        var selector = ((LambdaExpression)invocation.Arguments[1]).Compile();

        var match = source.FirstOrDefault(predicate);
        var resultType = invocation.Method.GetGenericArguments()[0];
        object? value = match is null ? null : selector.DynamicInvoke(match);

        var fromResult = typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(resultType);
        return fromResult.Invoke(null, new[] { value })!;
    }

    // محاكاة GetAllAsync مع Anonymous Type
    private static object InvokeProjectedGetAllAsync<TEntity>(IInvocation invocation, IEnumerable<TEntity> source)
        where TEntity : class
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
    }

    private static Order CreateActiveOrder(bool isActive = true, string? notes = null) =>
        new()
        {
            OrderId = DefaultOrderId,
            PeriodId = DefaultPeriodId,
            ReceiptNumber = "INV-0000100",
            IsActive = isActive,
            Notes = notes
        };

    private static Period CreateOpenPeriod(
        bool isClosed = false, bool isActive = true, bool isLocationActive = true) =>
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

    private static OrderDetail CreateActiveDetail(int unitId, decimal qty, decimal piecesPerUnit) =>
        new()
        {
            OrderId = DefaultOrderId,
            UnitId = unitId,
            Quantity = qty,
            PiecesPerUnitSnapshot = piecesPerUnit,
            IsActive = true
        };

    #endregion
}