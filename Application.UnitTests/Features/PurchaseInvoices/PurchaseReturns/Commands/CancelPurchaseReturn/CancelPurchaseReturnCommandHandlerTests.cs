using System.Collections;
using System.Linq.Expressions;
using Application.Features.PurchaseInvoices.PurchaseReturns.Commands.CancelPurchaseReturn;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.PurchaseInvoices.PurchaseReturns.Commands.CancelPurchaseReturn;

public class CancelPurchaseReturnCommandHandlerTests
{
    private readonly Mock<IGenericRepository<PurchaseReturn>> _returnRepoMock;
    private readonly Mock<IGenericRepository<PurchaseReturnItem>> _returnItemRepoMock;
    private readonly Mock<IGenericRepository<PurchaseInvoice>> _invoiceRepoMock;
    private readonly Mock<IGenericRepository<PurchaseInvoiceDetail>> _invoiceDetailRepoMock;
    private readonly Mock<IGenericRepository<InventoryBalance>> _inventoryBalanceRepoMock;
    private readonly Mock<IGenericRepository<InventoryLog>> _inventoryLogRepoMock;
    private readonly Mock<IGenericRepository<CashTransaction>> _cashRepoMock;
    private readonly Mock<IGenericRepository<PaymentAllocation>> _allocationRepoMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<ILocationRepository> _locationRepoMock;
    private readonly Mock<IPurchaseInventoryService> _purchaseInventoryServiceMock;

    private readonly CancelPurchaseReturnCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 25, 23, 30, 0);
    private const int DefaultUserId = 7;
    private const int DefaultReturnId = 300;
    private const int DefaultInvoiceId = 200;
    private const int DefaultLocationId = 1;

    public CancelPurchaseReturnCommandHandlerTests()
    {
        _returnRepoMock = new Mock<IGenericRepository<PurchaseReturn>>();
        _returnItemRepoMock = new Mock<IGenericRepository<PurchaseReturnItem>>();
        _invoiceRepoMock = new Mock<IGenericRepository<PurchaseInvoice>>();
        _invoiceDetailRepoMock = new Mock<IGenericRepository<PurchaseInvoiceDetail>>();
        _inventoryBalanceRepoMock = new Mock<IGenericRepository<InventoryBalance>>();
        _inventoryLogRepoMock = new Mock<IGenericRepository<InventoryLog>>();
        _cashRepoMock = new Mock<IGenericRepository<CashTransaction>>();
        _allocationRepoMock = new Mock<IGenericRepository<PaymentAllocation>>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _locationRepoMock = new Mock<ILocationRepository>();
        _purchaseInventoryServiceMock = new Mock<IPurchaseInventoryService>();

        // التجهيز الافتراضي للمسار السعيد
        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        SetupPurchaseReturn(CreateActiveReturn());
        SetupLocationActive(true);
        SetupHasClosedDrawerReceipt(false);
        SetupReturnItems(CreateReturnItem(detailId: 10, qtyReturned: 2m, piecesPerUnit: 6m)); // 12 حبة
        SetupInvoiceDetails(new PurchaseInvoiceDetail { DetailId = 10, UnitId = 1, Unit = new ProductUnit { ProductId = 50 } });
        SetupInventoryBalances(new InventoryBalance { LocationId = DefaultLocationId, ProductId = 50, Quantity = 20m });
        SetupLinkedCash();
        SetupOriginalInvoice(CreateOriginalInvoice(totalAmount: 10_000m, paymentStatusId: PaymentStatusConsts.Paid));
        SetupOtherActiveReturns();
        SetupActiveAllocations();
        SetupOtherCashRefunds();

        _sut = new CancelPurchaseReturnCommandHandler(
            _returnRepoMock.Object,
            _returnItemRepoMock.Object,
            _invoiceRepoMock.Object,
            _invoiceDetailRepoMock.Object,
            _inventoryBalanceRepoMock.Object,
            _inventoryLogRepoMock.Object,
            _cashRepoMock.Object,
            _allocationRepoMock.Object,
            _dateTimeMock.Object,
            _userMock.Object,
            _unitOfWorkMock.Object,
            _locationRepoMock.Object,
            _purchaseInventoryServiceMock.Object );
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
        var result = await _sut.Handle(new CancelPurchaseReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
    }

    // يفحص إرجاع 404 إذا لم يوجد مرتجع المشتريات المطلوب
    [Fact]
    public async Task Handle_WhenPurchaseReturnNotFound_ShouldReturn404Failure()
    {
        // Arrange
        SetupPurchaseReturn(null);

        // Act
        var result = await _sut.Handle(new CancelPurchaseReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }

    // يفحص إرجاع 409 إذا كان مرتجع المشتريات ملغى مسبقاً
    [Fact]
    public async Task Handle_WhenPurchaseReturnIsAlreadyCancelled_ShouldReturn409Failure()
    {
        // Arrange
        SetupPurchaseReturn(CreateActiveReturn(isActive: false));

        // Act
        var result = await _sut.Handle(new CancelPurchaseReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("ملغى مسبقاً");
    }

    // يفحص رفض الإلغاء برمز 400 إذا كان المخزن المرتبط بالمرتجع معطّلاً حالياً
    [Fact]
    public async Task Handle_WhenLocationIsInactive_ShouldReturn400Failure()
    {
        // Arrange
        SetupLocationActive(false);

        // Act
        var result = await _sut.Handle(new CancelPurchaseReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("المخزن المرتبط به معطّل");
    }

    // يفحص حماية الورديات المغلقة: منع الإلغاء برمز 409 إذا كانت للمرتجع حركة نقدية في درج الصندوق الرئيسي ضمن وردية مغلقة (اختبار للإصلاح #1)
    [Fact]
    public async Task Handle_WhenLinkedMainDrawerCashIsInClosedPeriod_ShouldReturn409WithoutOpeningTransaction()
    {
        // Arrange
        SetupHasClosedDrawerReceipt(true);

        // Act
        var result = await _sut.Handle(new CancelPurchaseReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("وردية مغلقة");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص رفض الإلغاء برمز 400 إذا لم يحتوِ المرتجع على أصناف فعالة أو فُقدت بيانات سطر الفاتورة الأصلية قبل فتح الترانزاكشن
    [Fact]
    public async Task Handle_WhenOriginalInvoiceDetailIsMissing_ShouldReturn400WithoutOpeningTransaction()
    {
        // Arrange
        SetupInvoiceDetails(); // فارغ

        // Act
        var result = await _sut.Handle(new CancelPurchaseReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region 2. المسار السعيد، دقة إعادة تقييم حالة الفاتورة، والحالات الحدية

    // يفحص المسار السعيد الكامل: إعادة الكمية للمخزن، توثيق InventoryLog موجب (Purchase)، تعطيل السطور وسند القبض ورأس المرتجع، وإعادة حالة الفاتورة الأصلية إلى Credit
    [Fact]
    public async Task Handle_WhenValidReturnCancelled_ShouldRestoreInventoryDeactivateAllAndRevertOriginalInvoiceToCredit()
    {
        // Arrange
        var purchaseReturn = CreateActiveReturn(notes: "مرتجع قديم");
        var returnItem = CreateReturnItem(detailId: 10, qtyReturned: 2m, piecesPerUnit: 6m); // 12 حبة
        var balance = new InventoryBalance { LocationId = DefaultLocationId, ProductId = 50, Quantity = 20m };
        var linkedCash = new CashTransaction { PurchaseReturnId = DefaultReturnId, IsActive = true };
        var originalInvoice = CreateOriginalInvoice(totalAmount: 10_000m, paymentStatusId: PaymentStatusConsts.Paid);

        SetupPurchaseReturn(purchaseReturn);
        SetupReturnItems(returnItem);
        SetupInventoryBalances(balance);
        SetupLinkedCash(linkedCash);
        SetupOriginalInvoice(originalInvoice);
        SetupActiveAllocations(); // 0 مدفوع

        var addedLogs = CaptureAddedLogs();

        // Act
        var result = await _sut.Handle(new CancelPurchaseReturnCommand(DefaultReturnId, Reason: "تراجع المورد"), CancellationToken.None);

        // Assert: النتيجة
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);

        // Assert: إعادة المخزون وسجل الدخول الموجب
        balance.Quantity.Should().Be(32m); // 20 + 12
        addedLogs.Should().ContainSingle();
        addedLogs[0].ChangeQuantity.Should().Be(12m);
        addedLogs[0].BalanceAfterChange.Should().Be(32m);
        addedLogs[0].ReasonTypeId.Should().Be(InventoryReasonConsts.Purchase);
        addedLogs[0].PurchaseReturnId.Should().Be(DefaultReturnId);

        // Assert: التعطيل المنطقي وتوثيق السبب
        returnItem.IsActive.Should().BeFalse();
        linkedCash.IsActive.Should().BeFalse();
        purchaseReturn.IsActive.Should().BeFalse();
        purchaseReturn.DeactivatedByUserId.Should().Be(DefaultUserId);
        purchaseReturn.Notes.Should().Be("مرتجع قديم | [إلغاء المرتجع]: تراجع المورد");

        // Assert: عودة الفاتورة الأصلية إلى Credit
        originalInvoice.PaymentStatusId.Should().Be(PaymentStatusConsts.Credit);

        // التحقق من استدعاء خدمة إعادة حساب متوسط التكلفة (WAC) بـ isAddingBack = true
        _purchaseInventoryServiceMock.Verify(s => s.AdjustCostOnReversalAsync(
            It.Is<IReadOnlyDictionary<int, (decimal BasePieces, decimal ValueYER)>>(d =>
                d.ContainsKey(50) && d[50].BasePieces == 12m),
            true,
            DefaultUserId,
            _fixedNow), Times.Once);

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص إنشاء سجل InventoryBalance جديد عند عدم وجود رصيد مسبق للمنتج في المخزن
    [Fact]
    public async Task Handle_WhenInventoryBalanceDoesNotExistInLocation_ShouldCreateNewBalance()
    {
        // Arrange
        SetupInventoryBalances(); // لا يوجد رصيد مسبق
        var addedBalances = new List<InventoryBalance>();
        _inventoryBalanceRepoMock
            .Setup(r => r.AddAsync(It.IsAny<InventoryBalance>()))
            .Callback<InventoryBalance>(b => addedBalances.Add(b))
            .ReturnsAsync((InventoryBalance b) => b);

        // Act
        var result = await _sut.Handle(new CancelPurchaseReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        addedBalances.Should().ContainSingle();
        addedBalances[0].LocationId.Should().Be(DefaultLocationId);
        addedBalances[0].ProductId.Should().Be(50);
        addedBalances[0].Quantity.Should().Be(12m);
    }

    // يفحص الإصلاح المحاسبي الحرج (طرح otherCashRefunds): عند وجود مرتجع آخر فعال استرد نقداً 2,000 من أصل 8,000 مدفوعة لفاتورة 10,000 -> صافي المدفوع 6,000 < صافي الفاتورة 8,000 -> تعود الفاتورة إلى Partial وليس Paid
    [Fact]
    public async Task Handle_WhenAnotherActiveReturnHasCashRefund_ShouldSubtractOtherCashRefundsAndRevertInvoiceToPartial()
    {
        // Arrange:
        // الفاتورة = 10,000، إجمالي المدفوع (grossPaid) = 8,000
        // مرتجع آخر فعال (ReturnId = 301) بمبلغ 2,000 واستردينا مقابله 2,000 كاش/بنك
        // صافي الفاتورة بعد إلغاء مرتجع اليوم = 10,000 - 2,000 = 8,000
        // صافي المدفوع الفعلي = 8,000 - 2,000 = 6,000 (< 8,000) -> يجب أن تتحول الفاتورة إلى Partial!
        var originalInvoice = CreateOriginalInvoice(totalAmount: 10_000m, paymentStatusId: PaymentStatusConsts.Paid);
        SetupOriginalInvoice(originalInvoice);
        SetupOtherActiveReturns(new PurchaseReturn { PurchaseReturnId = 301, PurchaseInvoiceId = DefaultInvoiceId, TotalCreditAmount = 2_000m, IsActive = true });
        SetupActiveAllocations(CreateAllocation(8_000m));
        SetupOtherCashRefunds(new CashTransaction
        {
            PurchaseReturnId = 301,
            OriginalAmount = 2_000m,
            IsActive = true,
            IsIncome = true,
            CashFlowDirection = CashFlowDirections.In
        });

        // Act
        var result = await _sut.Handle(new CancelPurchaseReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        originalInvoice.PaymentStatusId.Should().Be(PaymentStatusConsts.Partial);
    }

    // يفحص قص الملاحظات بأمان عند 1000 حرف لمنع خطأ SQL Truncation
    [Fact]
    public async Task Handle_WhenCombinedNotesExceed1000Chars_ShouldSafelyTruncateTo1000Chars()
    {
        // Arrange
        var purchaseReturn = CreateActiveReturn(notes: new string('م', 800));
        SetupPurchaseReturn(purchaseReturn);

        // Act
        var result = await _sut.Handle(new CancelPurchaseReturnCommand(DefaultReturnId, Reason: new string('س', 400)), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        purchaseReturn.Notes!.Length.Should().Be(1000);
    }

    // يفحص التراجع وإرجاع خطأ 500 عند حدوث استثناء مفاجئ أثناء الترانزاكشن
    [Fact]
    public async Task Handle_WhenExceptionOccursInsideTransaction_ShouldRollbackAndReturn500()
    {
        // Arrange
        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("DB Timeout"));

        // Act
        var result = await _sut.Handle(new CancelPurchaseReturnCommand(DefaultReturnId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(500);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    #endregion

    #region Helpers & Builders

    private void SetupPurchaseReturn(PurchaseReturn? pr) => _returnRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PurchaseReturn, bool>>>())).ReturnsAsync(pr);
    private void SetupOtherActiveReturns(params PurchaseReturn[] returns) => SetupProjectedGetAll(_returnRepoMock, returns);
    private void SetupLocationActive(bool isActive) => _locationRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Location, bool>>>())).ReturnsAsync(isActive);
    private void SetupHasClosedDrawerReceipt(bool hasClosed) => _cashRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>())).ReturnsAsync(hasClosed);
    private void SetupReturnItems(params PurchaseReturnItem[] items) => _returnItemRepoMock.Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<PurchaseReturnItem, bool>>>())).ReturnsAsync(items.ToList());
    private void SetupInvoiceDetails(params PurchaseInvoiceDetail[] details) => SetupProjectedGetAll(_invoiceDetailRepoMock, details);
    private void SetupInventoryBalances(params InventoryBalance[] balances) => _inventoryBalanceRepoMock.Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>())).ReturnsAsync(balances.ToList());
    private void SetupLinkedCash(params CashTransaction[] transactions) => _cashRepoMock.Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>())).ReturnsAsync(transactions.ToList());
    private void SetupOtherCashRefunds(params CashTransaction[] transactions) => SetupProjectedGetAll(_cashRepoMock, transactions);
    private void SetupOriginalInvoice(PurchaseInvoice? invoice) => _invoiceRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<PurchaseInvoice, bool>>>())).ReturnsAsync(invoice);
    private void SetupActiveAllocations(params PaymentAllocation[] allocations) => SetupProjectedGetAll(_allocationRepoMock, allocations);

    private List<InventoryLog> CaptureAddedLogs()
    {
        var list = new List<InventoryLog>();
        _inventoryLogRepoMock.Setup(r => r.AddAsync(It.IsAny<InventoryLog>())).Callback<InventoryLog>(l => list.Add(l)).ReturnsAsync((InventoryLog l) => l);
        return list;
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

    private static PurchaseReturn CreateActiveReturn(bool isActive = true, string? notes = null) =>
        new()
        {
            PurchaseReturnId = DefaultReturnId,
            PurchaseInvoiceId = DefaultInvoiceId,
            LocationId = DefaultLocationId,
            ReturnNumber = "PRET-0000300",
            TotalCreditAmount = 2_000m,
            IsActive = isActive,
            Notes = notes
        };

    private static PurchaseReturnItem CreateReturnItem(int detailId, decimal qtyReturned, decimal piecesPerUnit) =>
        new()
        {
            PurchaseReturnId = DefaultReturnId,
            DetailId = detailId,
            QuantityReturned = qtyReturned,
            PiecesPerUnitSnapshot = piecesPerUnit,
            IsActive = true
        };

    private static PurchaseInvoice CreateOriginalInvoice(decimal totalAmount, int paymentStatusId) =>
        new()
        {
            InvoiceId = DefaultInvoiceId,
            TotalAmount = totalAmount,
            PaymentStatusId = paymentStatusId,
            IsActive = true
        };

    private static PaymentAllocation CreateAllocation(decimal amount) =>
        new()
        {
            PurchaseInvoiceID = DefaultInvoiceId,
            AllocatedAmount = amount,
            IsActive = true,
            CashTransaction = new CashTransaction { IsActive = true, IsIncome = false, CashFlowDirection = CashFlowDirections.Out },
            PaymentBatch = new PaymentBatch { IsActive = true }
        };

    #endregion
}