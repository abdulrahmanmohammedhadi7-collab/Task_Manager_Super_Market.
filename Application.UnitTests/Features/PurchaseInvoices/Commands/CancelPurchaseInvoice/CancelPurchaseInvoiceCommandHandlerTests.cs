using System.Collections;
using System.Linq.Expressions;
using Application.Features.PurchaseInvoices.Commands.CancelPurchaseInvoice;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.PurchaseInvoices.Commands.CancelPurchaseInvoice;

public class CancelPurchaseInvoiceCommandHandlerTests
{
    private readonly Mock<IGenericRepository<PurchaseInvoice>> _invoiceRepoMock;
    private readonly Mock<IGenericRepository<PurchaseInvoiceDetail>> _detailRepoMock;
    private readonly Mock<IGenericRepository<PurchaseReturn>> _returnRepoMock;
    private readonly Mock<IGenericRepository<PaymentAllocation>> _allocationRepoMock;
    private readonly Mock<IGenericRepository<CashTransaction>> _cashRepoMock;
    private readonly Mock<IGenericRepository<PaymentBatch>> _batchRepoMock;
    private readonly Mock<IGenericRepository<ProductUnit>> _unitRepoMock;
    private readonly Mock<IGenericRepository<InventoryBalance>> _inventoryBalanceRepoMock;
    private readonly Mock<IGenericRepository<InventoryLog>> _inventoryLogRepoMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<IPurchaseInventoryService> _purchaseInventoryMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;

    private readonly CancelPurchaseInvoiceCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 25, 22, 0, 0);
    private const int DefaultUserId = 7;
    private const int DefaultInvoiceId = 200;
    private const int DefaultLocationId = 1;

    public CancelPurchaseInvoiceCommandHandlerTests()
    {
        _invoiceRepoMock = new Mock<IGenericRepository<PurchaseInvoice>>();
        _detailRepoMock = new Mock<IGenericRepository<PurchaseInvoiceDetail>>();
        _returnRepoMock = new Mock<IGenericRepository<PurchaseReturn>>();
        _allocationRepoMock = new Mock<IGenericRepository<PaymentAllocation>>();
        _cashRepoMock = new Mock<IGenericRepository<CashTransaction>>();
        _batchRepoMock = new Mock<IGenericRepository<PaymentBatch>>();
        _unitRepoMock = new Mock<IGenericRepository<ProductUnit>>();
        _inventoryBalanceRepoMock = new Mock<IGenericRepository<InventoryBalance>>();
        _inventoryLogRepoMock = new Mock<IGenericRepository<InventoryLog>>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _purchaseInventoryMock = new Mock<IPurchaseInventoryService>();

        // تجهيز المسار السعيد الافتراضي
        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        SetupInvoice(CreateActiveInvoice());
        SetupHasActiveReturns(false);
        SetupHasSubsequentPayments(false);
        SetupHasClosedDrawerPayment(false);
        SetupDetails(CreateDetail(unitId: 1, qty: 2m, bonus: 1m, piecesPerUnit: 6m)); // (2 + 1) × 6 = 18 حبة
        SetupUnits(new ProductUnit { UnitId = 1, ProductId = 10, Product = new Product { Name = "زيت طعام" } });
        SetupInventoryBalances(new InventoryBalance { LocationId = DefaultLocationId, ProductId = 10, Quantity = 30m });
        SetupImmediateAllocations();
        SetupCashTransactions();
        SetupPaymentBatches();

        _sut = new CancelPurchaseInvoiceCommandHandler(
            _invoiceRepoMock.Object,
            _detailRepoMock.Object,
            _returnRepoMock.Object,
            _allocationRepoMock.Object,
            _cashRepoMock.Object,
            _batchRepoMock.Object,
            _unitRepoMock.Object,
            _inventoryBalanceRepoMock.Object,
            _inventoryLogRepoMock.Object,
            _dateTimeMock.Object,
            _userMock.Object,
            _unitOfWorkMock.Object,
            _purchaseInventoryMock.Object);
    }

    #region 1. حالات الرفض وشروط الحماية المحاسبية

    // يفحص رفض الإلغاء برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure(int userId)
    {
        // Arrange
        _userMock.Setup(u => u.UserId).Returns(userId);

        // Act
        var result = await _sut.Handle(new CancelPurchaseInvoiceCommand(DefaultInvoiceId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
    }

    // يفحص إرجاع 404 إذا لم توجد فاتورة المشتريات المطلوبة
    [Fact]
    public async Task Handle_WhenInvoiceDoesNotExist_ShouldReturn404Failure()
    {
        // Arrange
        SetupInvoice(null);

        // Act
        var result = await _sut.Handle(new CancelPurchaseInvoiceCommand(DefaultInvoiceId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }

    // يفحص إرجاع 409 إذا كانت فاتورة المشتريات ملغاة مسبقاً
    [Fact]
    public async Task Handle_WhenInvoiceIsAlreadyCancelled_ShouldReturn409Failure()
    {
        // Arrange
        SetupInvoice(CreateActiveInvoice(isActive: false));

        // Act
        var result = await _sut.Handle(new CancelPurchaseInvoiceCommand(DefaultInvoiceId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("ملغاة مسبقاً");
    }

    // يفحص منع الإلغاء برمز 409 لوجود مرتجعات مشتريات فعالة مرتبطة بالفاتورة
    [Fact]
    public async Task Handle_WhenActivePurchaseReturnsExist_ShouldReturn409Failure()
    {
        // Arrange
        SetupHasActiveReturns(true);

        // Act
        var result = await _sut.Handle(new CancelPurchaseInvoiceCommand(DefaultInvoiceId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("مرتجعات مشتريات فعالة");
    }

    // يفحص منع الإلغاء برمز 409 لوجود سندات سداد لاحقة مخصصة للفاتورة
    [Fact]
    public async Task Handle_WhenSubsequentSupplierPaymentsExist_ShouldReturn409Failure()
    {
        // Arrange
        SetupHasSubsequentPayments(true);

        // Act
        var result = await _sut.Handle(new CancelPurchaseInvoiceCommand(DefaultInvoiceId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("سندات سداد لاحقة");
    }

    // يفحص حماية الورديات المغلقة: منع الإلغاء برمز 409 إذا كانت الفاتورة تحتوي على دفعة نقدية من درج الكاشير ضمن وردية مغلقة
    [Fact]
    public async Task Handle_WhenInvoiceHasMainDrawerPaymentInClosedPeriod_ShouldReturn409Failure()
    {
        // Arrange
        SetupInvoice(CreateActiveInvoice(periodId: 5));
        SetupHasClosedDrawerPayment(true);

        // Act
        var result = await _sut.Handle(new CancelPurchaseInvoiceCommand(DefaultInvoiceId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("وردية مغلقة");
    }

    // يفحص عدم استعلام فحص الوردية المغلقة أصلاً عندما تكون الفاتورة بدون وردية (PeriodId == null)
    [Fact]
    public async Task Handle_WhenInvoicePeriodIdIsNull_ShouldSkipClosedDrawerCheck()
    {
        // Arrange
        SetupInvoice(CreateActiveInvoice(periodId: null));

        // Act
        var result = await _sut.Handle(new CancelPurchaseInvoiceCommand(DefaultInvoiceId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _cashRepoMock.Verify(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>()), Times.Never);
    }

    // يفحص رفض الإلغاء برمز 400 إذا لم تحتوِ الفاتورة على أصناف فعالة أو فُقدت بيانات إحدى الوحدات قبل فتح الترانزاكشن
    [Fact]
    public async Task Handle_WhenProductUnitMappingIsMissing_ShouldReturn400WithoutOpeningTransaction()
    {
        // Arrange
        SetupUnits(); // فارغ

        // Act
        var result = await _sut.Handle(new CancelPurchaseInvoiceCommand(DefaultInvoiceId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص التراجع ومنع الإلغاء برمز 409 إذا كان رصيد المخزن لا يكفي لسحب مجموع الكمية + البونص (حتى عند تكرار المنتج في سطرين)
    [Fact]
    public async Task Handle_WhenCombinedStockForProductIncludingBonusIsInsufficient_ShouldRollbackAndReturn409()
    {
        // Arrange:
        // سطر1: (2 + 1 بونص) × 6 = 18 حبة، سطر2: (1 + 0) × 6 = 6 حبات -> المجموع 24 حبة، المتاح 20 فقط!
        SetupDetails(
            CreateDetail(unitId: 1, qty: 2m, bonus: 1m, piecesPerUnit: 6m),
            CreateDetail(unitId: 1, qty: 1m, bonus: 0m, piecesPerUnit: 6m));

        var balance = new InventoryBalance { LocationId = DefaultLocationId, ProductId = 10, Quantity = 20m };
        SetupInventoryBalances(balance);

        // Act
        var result = await _sut.Handle(new CancelPurchaseInvoiceCommand(DefaultInvoiceId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("20").And.Contain("24");
        balance.Quantity.Should().Be(20m); // لم يتأثر الرصيد بخصم جزئي

        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region 2. المسار السعيد، الحالات الحدية، ومعالجة الاستثناءات

    // يفحص المسار السعيد الكامل: سحب الكمية + البونص من المخزون، توثيق InventoryLog سالب (ReturnOut)، تعطيل التفاصيل والتخصيصات والسندات والحزمة ورأس الفاتورة وتوثيق السبب
    [Fact]
    public async Task Handle_WhenValidInvoiceWithBonusAndImmediatePayments_ShouldReverseInventoryAndPaymentsAndCommit()
    {
        // Arrange: الرصيد 30، الكمية 2 + بونص 1 × 6 = 18 حبة تُسحب -> الرصيد يصبح 12
        var invoice = CreateActiveInvoice(notes: "فاتورة صباحية");
        var detail = CreateDetail(unitId: 1, qty: 2m, bonus: 1m, piecesPerUnit: 6m);
        var balance = new InventoryBalance { LocationId = DefaultLocationId, ProductId = 10, Quantity = 30m };
        var allocation = new PaymentAllocation { PurchaseInvoiceID = DefaultInvoiceId, TransactionID = 70, PaymentBatchID = 80, IsActive = true };
        var cashTx = new CashTransaction { TransactionId = 70, IsActive = true };
        var batch = new PaymentBatch { PaymentBatchID = 80, IsActive = true };

        SetupInvoice(invoice);
        SetupDetails(detail);
        SetupInventoryBalances(balance);
        SetupImmediateAllocations(allocation);
        SetupCashTransactions(cashTx);
        SetupPaymentBatches(batch);

        var addedLogs = CaptureAddedLogs();

        // Act
        var result = await _sut.Handle(new CancelPurchaseInvoiceCommand(DefaultInvoiceId, Reason: "  خطأ تسعير  "), CancellationToken.None);

        // Assert: النتيجة
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);

        // Assert: المخزون وسجل الحركة السالب
        balance.Quantity.Should().Be(12m); // 30 - 18
        addedLogs.Should().ContainSingle();
        addedLogs[0].ChangeQuantity.Should().Be(-18m);
        addedLogs[0].BalanceAfterChange.Should().Be(12m);
        addedLogs[0].ReasonTypeId.Should().Be(InventoryReasonConsts.ReturnOut);
        addedLogs[0].PurchaseInvoiceId.Should().Be(DefaultInvoiceId);

        // Assert: تعطيل التفاصيل والتخصيصات والسندات والحزمة ورأس الفاتورة
        detail.IsActive.Should().BeFalse();
        detail.DeactivatedByUserId.Should().Be(DefaultUserId);

        allocation.IsActive.Should().BeFalse();
        allocation.DeactivatedByUserID.Should().Be(DefaultUserId);

        cashTx.IsActive.Should().BeFalse();
        cashTx.DeactivatedByUserId.Should().Be(DefaultUserId);

        batch.IsActive.Should().BeFalse();
        batch.DeactivatedByUserID.Should().Be(DefaultUserId);

        invoice.IsActive.Should().BeFalse();
        invoice.DeactivatedByUserId.Should().Be(DefaultUserId);
        invoice.DeactivatedDate.Should().Be(_fixedNow);
        invoice.Notes.Should().Be("فاتورة صباحية | [إلغاء فاتورة الشراء]: خطأ تسعير");

        // Assert: التأكد من عكس التكلفة المرتبطة بالكمية المسحوبة
        _purchaseInventoryMock.Verify(s => s.AdjustCostOnReversalAsync(
            It.Is<IReadOnlyDictionary<int, (decimal BasePieces, decimal ValueYER)>>(
                d => d.ContainsKey(10) && d[10].BasePieces == 18m),
            false,
            DefaultUserId,
            _fixedNow), Times.Once);

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص نجاح إلغاء فاتورة آجلة بالكامل (بدون تخصيصات فورية) دون استدعاء مستودع الحزم أو حركات الصندوق
    [Fact]
    public async Task Handle_WhenCreditInvoiceWithNoImmediateAllocations_ShouldSkipCashAndBatchQueries()
    {
        // Arrange
        SetupImmediateAllocations();

        // Act
        var result = await _sut.Handle(new CancelPurchaseInvoiceCommand(DefaultInvoiceId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _cashRepoMock.Verify(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>()), Times.Never);
        _batchRepoMock.Verify(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<PaymentBatch, bool>>>()), Times.Never);
    }

    // يفحص حماية الملاحظات من تجاوز 1000 حرف عند دمج ملاحظة قديمة طويلة مع سبب إلغاء طويل
    [Fact]
    public async Task Handle_WhenCombinedNotesExceed1000Chars_ShouldSafelyTruncateTo1000Chars()
    {
        // Arrange
        var invoice = CreateActiveInvoice(notes: new string('ن', 800));
        SetupInvoice(invoice);

        // Act
        var result = await _sut.Handle(new CancelPurchaseInvoiceCommand(DefaultInvoiceId, Reason: new string('س', 400)), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        invoice.Notes!.Length.Should().Be(1000);
    }

    // يفحص عمل Rollback وإرجاع خطأ 500 عند حدوث استثناء مفاجئ أثناء الترانزاكشن
    [Fact]
    public async Task Handle_WhenExceptionOccursInsideTransaction_ShouldRollbackAndReturn500()
    {
        // Arrange
        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("DB Deadlock"));

        // Act
        var result = await _sut.Handle(new CancelPurchaseInvoiceCommand(DefaultInvoiceId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(500);
        result.ErrorMessage.Should().Contain("DB Deadlock");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }


 

    #endregion

    #region Helpers & Builders

    private void SetupInvoice(PurchaseInvoice? invoice) =>
        _invoiceRepoMock
            .Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PurchaseInvoice, bool>>>()))
            .ReturnsAsync(invoice);

    private void SetupHasActiveReturns(bool hasReturns) =>
        _returnRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PurchaseReturn, bool>>>()))
            .ReturnsAsync(hasReturns);

    private void SetupHasSubsequentPayments(bool hasPayments) =>
        _allocationRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PaymentAllocation, bool>>>()))
            .ReturnsAsync(hasPayments);

    private void SetupHasClosedDrawerPayment(bool hasClosedPayment) =>
        _cashRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>()))
            .ReturnsAsync(hasClosedPayment);

    private void SetupDetails(params PurchaseInvoiceDetail[] details) =>
        _detailRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<PurchaseInvoiceDetail, bool>>>()))
            .ReturnsAsync(details.ToList());

    private void SetupUnits(params ProductUnit[] units)
    {
        _unitRepoMock
            .Setup(r => r.GetAllAsync(
                It.IsAny<Expression<Func<ProductUnit, It.IsAnyType>>>(),
                It.IsAny<Expression<Func<ProductUnit, bool>>?>(),
                It.IsAny<Func<IQueryable<ProductUnit>, IOrderedQueryable<ProductUnit>>?>()))
            .Returns(new InvocationFunc(invocation =>
            {
                var selector = ((LambdaExpression)invocation.Arguments[0]).Compile();
                var predicateExpr = invocation.Arguments[1] as Expression<Func<ProductUnit, bool>>;
                var filtered = predicateExpr is null ? units : units.Where(predicateExpr.Compile());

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

    private void SetupInventoryBalances(params InventoryBalance[] balances) =>
        _inventoryBalanceRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>()))
            .ReturnsAsync(balances.ToList());

    private void SetupImmediateAllocations(params PaymentAllocation[] allocations) =>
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

    private static PurchaseInvoice CreateActiveInvoice(bool isActive = true, int? periodId = null, string? notes = null) =>
        new()
        {
            InvoiceId = DefaultInvoiceId,
            InvoiceNumber = "PUR-0000200",
            LocationId = DefaultLocationId,
            PeriodId = periodId,
            IsActive = isActive,
            Notes = notes
        };

    private static PurchaseInvoiceDetail CreateDetail(int unitId, decimal qty, decimal bonus, decimal piecesPerUnit) =>
        new()
        {
            InvoiceId = DefaultInvoiceId,
            UnitId = unitId,
            Quantity = qty,
            BonusQuantity = bonus,
            PiecesPerUnitSnapshot = piecesPerUnit,
            IsActive = true
        };

    #endregion
}