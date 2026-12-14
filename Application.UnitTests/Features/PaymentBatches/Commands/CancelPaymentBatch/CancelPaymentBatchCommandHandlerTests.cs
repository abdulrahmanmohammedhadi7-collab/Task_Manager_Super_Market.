using System.Collections;
using System.Linq.Expressions;
using Application.Features.PaymentBatches.Commands.CancelPaymentBatch;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.PaymentBatches.Commands.CancelPaymentBatch;

public class CancelPaymentBatchCommandHandlerTests
{
    private readonly Mock<IGenericRepository<PaymentBatch>> _batchRepoMock;
    private readonly Mock<IGenericRepository<CashTransaction>> _cashRepoMock;
    private readonly Mock<IGenericRepository<PaymentAllocation>> _allocationRepoMock;
    private readonly Mock<IGenericRepository<Order>> _orderRepoMock;
    private readonly Mock<IGenericRepository<OrderReturn>> _orderReturnRepoMock;
    private readonly Mock<IGenericRepository<PurchaseInvoice>> _purchaseRepoMock;
    private readonly Mock<IGenericRepository<PurchaseReturn>> _purchaseReturnRepoMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;

    private readonly CancelPaymentBatchCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 20, 0, 0);
    private const int DefaultUserId = 7;
    private const int DefaultBatchId = 500;

    public CancelPaymentBatchCommandHandlerTests()
    {
        _batchRepoMock = new Mock<IGenericRepository<PaymentBatch>>();
        _cashRepoMock = new Mock<IGenericRepository<CashTransaction>>();
        _allocationRepoMock = new Mock<IGenericRepository<PaymentAllocation>>();
        _orderRepoMock = new Mock<IGenericRepository<Order>>();
        _orderReturnRepoMock = new Mock<IGenericRepository<OrderReturn>>();
        _purchaseRepoMock = new Mock<IGenericRepository<PurchaseInvoice>>();
        _purchaseReturnRepoMock = new Mock<IGenericRepository<PurchaseReturn>>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        SetupBatch(CreateActiveBatch());
        SetupCashForAny();
        SetupCashTracked();
        SetupCashProjected();
        SetupAllocationsTracked();
        SetupAllocationsProjected();
        SetupOrdersTracked();
        SetupOrderReturns();
        SetupPurchasesTracked();
        SetupPurchaseReturns();

        _sut = new CancelPaymentBatchCommandHandler(
            _batchRepoMock.Object,
            _cashRepoMock.Object,
            _allocationRepoMock.Object,
            _orderRepoMock.Object,
            _orderReturnRepoMock.Object,
            _purchaseRepoMock.Object,
            _purchaseReturnRepoMock.Object,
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
        _userMock.Setup(u => u.UserId).Returns(userId);
        (await _sut.Handle(new CancelPaymentBatchCommand(DefaultBatchId), CancellationToken.None)).StatusCode.Should().Be(401);
    }

    // يفحص إرجاع 404 إذا لم يوجد السند، و409 إذا كان ملغى مسبقاً
    [Fact]
    public async Task Handle_WhenBatchNotFoundOrAlreadyCancelled_ShouldReturn404Or409()
    {
        SetupBatch(null);
        (await _sut.Handle(new CancelPaymentBatchCommand(DefaultBatchId), CancellationToken.None)).StatusCode.Should().Be(404);

        SetupBatch(CreateActiveBatch(isActive: false));
        (await _sut.Handle(new CancelPaymentBatchCommand(DefaultBatchId), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص منع إلغاء حزمة دفع مرتبطة بدفعة فورية داخل فاتورة بيع أو شراء مباشرة برمز 409 دون فتح ترانزاكشن
    [Theory]
    [InlineData(100, null)] // فاتورة بيع مباشرة
    [InlineData(null, 200)] // فاتورة شراء مباشرة
    public async Task Handle_WhenBatchIsDirectInvoicePayment_ShouldReturn409WithoutOpeningTransaction(int? orderId, int? purchaseId)
    {
        // Arrange
        SetupCashForAny(new CashTransaction
        {
            PaymentBatchId = DefaultBatchId,
            IsActive = true,
            OrderId = orderId,
            PurchaseInvoiceId = purchaseId
        });

        // Act
        var result = await _sut.Handle(new CancelPaymentBatchCommand(DefaultBatchId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("دفعة فورية داخل فاتورة مباشرة");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص حماية الورديات المغلقة: منع إلغاء السند برمز 409 إذا كانت له حركة نقدية في درج الكاشير رقم 1 ضمن وردية مغلقة
    [Fact]
    public async Task Handle_WhenBatchHasMainDrawerTransactionInClosedPeriod_ShouldReturn409WithoutOpeningTransaction()
    {
        // Arrange
        SetupCashForAny(new CashTransaction
        {
            PaymentBatchId = DefaultBatchId,
            IsActive = true,
            AccountId = SystemAccountConsts.MainCashAccountId,
            Period = new Period { IsClosed = true }
        });

        // Act
        var result = await _sut.Handle(new CancelPaymentBatchCommand(DefaultBatchId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("وردية مغلقة");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region 2. المسارات السعيدة (إعادة تقييم فواتير المبيعات والمشتريات) والحدود والاستثناء

    // يفحص إلغاء سند قبض عميل: تعطيل الحزمة والسند والتخصيصات وتوثيق السبب وإعادة فواتير المبيعات المتأثرة إلى Partial و Credit
    [Fact]
    public async Task Handle_WhenCustomerReceiptBatchCancelled_ShouldDeactivateAllAndRevertAffectedOrdersStatuses()
    {
        // Arrange:
        // فاتورة 1 (10,000 Paid): لها تخصيص آخر فعال (4,000) -> بعد إلغاء السند تعود Partial
        // فاتورة 2 (5,000 Paid): ليس لها أي تخصيصات أخرى -> بعد إلغاء السند تعود Credit
        var batch = CreateActiveBatch(notes: "سند قبض عميل");
        var tx = new CashTransaction { PaymentBatchId = DefaultBatchId, IsActive = true };
        var alloc1 = new PaymentAllocation { PaymentBatchID = DefaultBatchId, OrderID = 1, AllocatedAmount = 6_000m, IsActive = true };
        var alloc2 = new PaymentAllocation { PaymentBatchID = DefaultBatchId, OrderID = 2, AllocatedAmount = 5_000m, IsActive = true };

        var order1 = new Order { OrderId = 1, TotalAmountYer = 10_000m, PaymentStatusId = PaymentStatusConsts.Paid, IsActive = true };
        var order2 = new Order { OrderId = 2, TotalAmountYer = 5_000m, PaymentStatusId = PaymentStatusConsts.Paid, IsActive = true };

        var otherAllocForOrder1 = new PaymentAllocation
        {
            PaymentBatchID = 499,
            OrderID = 1,
            AllocatedAmount = 4_000m,
            IsActive = true,
            CashTransaction = new CashTransaction { IsActive = true, IsIncome = true, CashFlowDirection = CashFlowDirections.In },
            PaymentBatch = new PaymentBatch { IsActive = true }
        };

        SetupBatch(batch);
        SetupCashTracked(tx);
        SetupAllocationsTracked(alloc1, alloc2);
        SetupAllocationsProjected(alloc1, alloc2, otherAllocForOrder1);
        SetupOrdersTracked(order1, order2);

        // Act
        var result = await _sut.Handle(new CancelPaymentBatchCommand(DefaultBatchId, Reason: "شيك مرتجع"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);

        tx.IsActive.Should().BeFalse();
        alloc1.IsActive.Should().BeFalse();
        alloc2.IsActive.Should().BeFalse();
        batch.IsActive.Should().BeFalse();
        batch.DeactivatedByUserID.Should().Be(DefaultUserId);
        batch.Notes.Should().Be("سند قبض عميل | [إلغاء السند]: شيك مرتجع");

        order1.PaymentStatusId.Should().Be(PaymentStatusConsts.Partial);
        order2.PaymentStatusId.Should().Be(PaymentStatusConsts.Credit);

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص إلغاء سند صرف مورد مع وجود مرتجع مشتريات واسترداد نقدي: يعيد تقييم حالة فاتورة المشتريات بدقة إلى Partial
    [Fact]
    public async Task Handle_WhenSupplierPaymentBatchCancelledWithReturnsAndCashRefund_ShouldRevertPurchaseInvoiceToPartial()
    {
        // Arrange:
        // فاتورة مشتريات 200 (10,000 Paid)، مرتجع مشتريات 301 (2,000) مسترد نقداً (2,000) -> netInv = 8,000
        // تخصيص آخر فعال (6,000) -> netPaid = 6,000 - 2,000 = 4,000 (< 8,000) -> تعود الفاتورة إلى Partial
        var alloc = new PaymentAllocation { PaymentBatchID = DefaultBatchId, PurchaseInvoiceID = 200, AllocatedAmount = 4_000m, IsActive = true };
        var inv = new PurchaseInvoice { InvoiceId = 200, TotalAmount = 10_000m, PaymentStatusId = PaymentStatusConsts.Paid, IsActive = true };

        var otherAlloc = new PaymentAllocation
        {
            PaymentBatchID = 498,
            PurchaseInvoiceID = 200,
            AllocatedAmount = 6_000m,
            IsActive = true,
            CashTransaction = new CashTransaction { IsActive = true, IsIncome = false, CashFlowDirection = CashFlowDirections.Out },
            PaymentBatch = new PaymentBatch { IsActive = true }
        };

        SetupAllocationsTracked(alloc);
        SetupAllocationsProjected(alloc, otherAlloc);
        SetupPurchasesTracked(inv);
        SetupPurchaseReturns(new PurchaseReturn { PurchaseReturnId = 301, PurchaseInvoiceId = 200, TotalCreditAmount = 2_000m, IsActive = true });
        SetupCashProjected(new CashTransaction
        {
            PurchaseReturnId = 301, OriginalAmount = 2_000m, IsActive = true, IsIncome = true, CashFlowDirection = CashFlowDirections.In
        });

        // Act
        var result = await _sut.Handle(new CancelPaymentBatchCommand(DefaultBatchId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        inv.PaymentStatusId.Should().Be(PaymentStatusConsts.Partial);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص حماية الملاحظات من تجاوز 1000 حرف عند دمج ملاحظة قديمة طويلة مع سبب إلغاء طويل
    [Fact]
    public async Task Handle_WhenCombinedNotesExceed1000Chars_ShouldSafelyTruncateTo1000Chars()
    {
        // Arrange
        var batch = CreateActiveBatch(notes: new string('س', 800));
        SetupBatch(batch);

        // Act
        var result = await _sut.Handle(new CancelPaymentBatchCommand(DefaultBatchId, Reason: new string('م', 400)), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        batch.Notes!.Length.Should().Be(1000);
    }

    // يفحص التراجع وإرجاع خطأ 500 عند حدوث استثناء مفاجئ أثناء الترانزاكشن
    [Fact]
    public async Task Handle_WhenExceptionOccursInsideTransaction_ShouldRollbackAndReturn500()
    {
        // Arrange
        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("DB Deadlock"));

        // Act
        var result = await _sut.Handle(new CancelPaymentBatchCommand(DefaultBatchId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(500);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    #endregion

    #region Helpers & Builders

    private void SetupBatch(PaymentBatch? batch) => _batchRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PaymentBatch, bool>>>())).ReturnsAsync(batch);
    private void SetupCashForAny(params CashTransaction[] txs) => _cashRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>())).ReturnsAsync((Expression<Func<CashTransaction, bool>> pred) => txs.Any(pred.Compile()));
    private void SetupCashTracked(params CashTransaction[] txs) => _cashRepoMock.Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>())).ReturnsAsync(txs.ToList());
    private void SetupCashProjected(params CashTransaction[] txs) => SetupProjectedGetAll(_cashRepoMock, txs);
    private void SetupAllocationsTracked(params PaymentAllocation[] allocs) => _allocationRepoMock.Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<PaymentAllocation, bool>>>())).ReturnsAsync(allocs.ToList());
    private void SetupAllocationsProjected(params PaymentAllocation[] allocs) => SetupProjectedGetAll(_allocationRepoMock, allocs);
    private void SetupOrdersTracked(params Order[] orders) => _orderRepoMock.Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<Order, bool>>>())).ReturnsAsync(orders.ToList());
    private void SetupOrderReturns(params OrderReturn[] returns) => SetupProjectedGetAll(_orderReturnRepoMock, returns);
    private void SetupPurchasesTracked(params PurchaseInvoice[] invoices) => _purchaseRepoMock.Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<PurchaseInvoice, bool>>>())).ReturnsAsync(invoices.ToList());
    private void SetupPurchaseReturns(params PurchaseReturn[] returns) => SetupProjectedGetAll(_purchaseReturnRepoMock, returns);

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

    private static PaymentBatch CreateActiveBatch(bool isActive = true, string? notes = null) =>
        new()
        {
            PaymentBatchID = DefaultBatchId,
            IsActive = isActive,
            Notes = notes
        };

    #endregion
}