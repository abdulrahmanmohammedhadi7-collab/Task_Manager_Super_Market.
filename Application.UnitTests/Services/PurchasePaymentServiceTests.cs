using System.Collections;
using System.Linq.Expressions;
using Application.Features.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Services;

public class PurchasePaymentServiceTests
{
    private readonly Mock<IFinancialAccountRepository> _financialAccountRepoMock;
    private readonly Mock<IPaymentMethodCacheService> _paymentMethodCacheMock;
    private readonly Mock<IGenericRepository<PaymentBatch>> _batchRepoMock;
    private readonly Mock<IGenericRepository<CashTransaction>> _cashRepoMock;
    private readonly Mock<IGenericRepository<PaymentAllocation>> _allocationRepoMock;

    private readonly PurchasePaymentService _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 25, 17, 0, 0);
    private const int DefaultUserId = 7;

    public PurchasePaymentServiceTests()
    {
        _financialAccountRepoMock = new Mock<IFinancialAccountRepository>();
        _paymentMethodCacheMock = new Mock<IPaymentMethodCacheService>();
        _batchRepoMock = new Mock<IGenericRepository<PaymentBatch>>();
        _cashRepoMock = new Mock<IGenericRepository<CashTransaction>>();
        _allocationRepoMock = new Mock<IGenericRepository<PaymentAllocation>>();

        // التجهيز الافتراضي للمسار السعيد
        SetupDefaultPaymentMethods();
        SetupAccounts(
            new FinancialAccount { AccountId = SystemAccountConsts.MainCashAccountId, AccountTypeId = AccountTypeConsts.Cash, BaseCurrencyId = CurrencyConsts.YER, IsActive = true },
            new FinancialAccount { AccountId = 3, AccountTypeId = AccountTypeConsts.Cash, BaseCurrencyId = CurrencyConsts.YER, IsActive = true }, // الخزينة
            new FinancialAccount { AccountId = 4, AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = CurrencyConsts.YER, IsActive = true }); // البنك

        SetupAccountBalances(new Dictionary<int, decimal>
        {
            [SystemAccountConsts.MainCashAccountId] = 100_000m,
            [3] = 500_000m,
            [4] = 1_000_000m
        });

        _cashRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>()))
            .ReturnsAsync(false);

        _sut = new PurchasePaymentService(
            _financialAccountRepoMock.Object,
            _paymentMethodCacheMock.Object,
            _batchRepoMock.Object,
            _cashRepoMock.Object,
            _allocationRepoMock.Object);
    }

    #region 1. الحمايات الأولية، طرق الدفع، قاعدة الصندوق، التوافق المالي، والمرجع

    // يفحص النجاح الفوري دون لمس الكاش أو المستودعات عندما تكون قائمة الدفعات فارغة (شراء آجل 100%)
    [Fact]
    public async Task ProcessImmediatePaymentsAsync_WhenPaymentsListIsEmpty_ShouldReturnSuccessWithoutTouchingDependencies()
    {
        // Arrange
        var invoice = CreateInvoice();

        // Act
        var result = await _sut.ProcessImmediatePaymentsAsync(
            invoice, new List<CreatePurchasePaymentItemDto>(), periodId: null, CurrencyConsts.YER, 1m, DefaultUserId, _fixedNow);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _paymentMethodCacheMock.Verify(c => c.GetActivePaymentMethodsAsync(), Times.Never);
        _batchRepoMock.Verify(r => r.AddAsync(It.IsAny<PaymentBatch>()), Times.Never);
    }

    // يفحص رفض الصرف إذا كان سعر الصرف صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-140)]
    public async Task ProcessImmediatePaymentsAsync_WhenExchangeRateIsInvalid_ShouldReturnFailure(decimal rate)
    {
        // Arrange
        var payments = new[] { new CreatePurchasePaymentItemDto(PaymentMethodConsts.Cash, 3, 1_000m) };

        // Act
        var result = await _sut.ProcessImmediatePaymentsAsync(
            CreateInvoice(), payments, periodId: null, currencyId: 3, exchangeRate: rate, DefaultUserId, _fixedNow);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("سعر الصرف");
    }

    // يفحص رفض الصرف إذا كان مبلغ الدفعة صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-500)]
    public async Task ProcessImmediatePaymentsAsync_WhenPaymentAmountIsZeroOrNegative_ShouldReturnFailure(decimal amount)
    {
        // Arrange
        var payments = new[] { new CreatePurchasePaymentItemDto(PaymentMethodConsts.Cash, 3, amount) };

        // Act
        var result = await _sut.ProcessImmediatePaymentsAsync(
            CreateInvoice(), payments, periodId: null, CurrencyConsts.YER, 1m, DefaultUserId, _fixedNow);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("مبلغ الدفعة");
    }

    // يفحص رفض الدفع من الصندوق الرئيسي (حساب رقم 1) إذا لم توجد وردية مفتوحة (periodId == null)
    [Fact]
    public async Task ProcessImmediatePaymentsAsync_WhenMainCashAccountUsedWithoutOpenPeriod_ShouldReturnFailure()
    {
        // Arrange
        var payments = new[]
        {
            new CreatePurchasePaymentItemDto(PaymentMethodConsts.Cash, SystemAccountConsts.MainCashAccountId, 5_000m)
        };

        // Act
        var result = await _sut.ProcessImmediatePaymentsAsync(
            CreateInvoice(), payments, periodId: null, CurrencyConsts.YER, 1m, DefaultUserId, _fixedNow);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("الصندوق الرئيسي يتطلب وجود وردية مفتوحة");
    }

    // يفحص رفض الدفع إذا كانت طريقة الدفع غير موجودة في الكاش أو تتطلب مرجعاً ولم يُدخل
    [Theory]
    [InlineData(99, "REF-1", "غير موجودة")]           // طريقة دفع غير موجودة
    [InlineData(PaymentMethodConsts.BankTransfer, null, "تتطلب إدخال رقم المرجع")] // مرجع مفقود
    [InlineData(PaymentMethodConsts.BankTransfer, "   ", "تتطلب إدخال رقم المرجع")] // مرجع مسافات
    public async Task ProcessImmediatePaymentsAsync_WhenPaymentMethodOrReferenceIsInvalid_ShouldReturnFailure(
        int methodId, string? reference, string expectedErrorFragment)
    {
        // Arrange
        var payments = new[] { new CreatePurchasePaymentItemDto(methodId, AccountId: 4, Amount: 1_000m, ReferenceNumber: reference) };

        // Act
        var result = await _sut.ProcessImmediatePaymentsAsync(
            CreateInvoice(), payments, periodId: null, CurrencyConsts.YER, 1m, DefaultUserId, _fixedNow);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain(expectedErrorFragment);
    }

    // يفحص رفض الدفع إذا كان أحد الحسابات المالية غير موجود أو معطلاً (IsActive == false)
    [Fact]
    public async Task ProcessImmediatePaymentsAsync_WhenAccountIsInactiveOrNotFound_ShouldReturnFailure()
    {
        // Arrange: الحساب 4 معطّل
        SetupAccounts(new FinancialAccount { AccountId = 4, AccountTypeId = AccountTypeConsts.Bank, IsActive = false });
        var payments = new[] { new CreatePurchasePaymentItemDto(PaymentMethodConsts.BankTransfer, 4, 1_000m, "TR-1") };

        // Act
        var result = await _sut.ProcessImmediatePaymentsAsync(
            CreateInvoice(), payments, periodId: null, CurrencyConsts.YER, 1m, DefaultUserId, _fixedNow);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("غير موجود أو معطّل");
    }

    // يفحص رفض الدفع إذا كان نوع الحساب لا يتوافق محاسبياً مع طريقة الدفع (مثل تحويل بنكي من صندوق نقدي أو كاش من بنك)
    [Theory]
    [InlineData(PaymentMethodConsts.BankTransfer, 3, "TR-1")] // تحويل بنكي من خزينة نقدية
    [InlineData(PaymentMethodConsts.Cash, 4, null)]           // دفع كاش من حساب بنكي
    public async Task ProcessImmediatePaymentsAsync_WhenAccountIsIncompatibleWithPaymentMethod_ShouldReturnFailure(
        int methodId, int accountId, string? reference)
    {
        // Arrange
        var payments = new[] { new CreatePurchasePaymentItemDto(methodId, accountId, 1_000m, reference) };

        // Act
        var result = await _sut.ProcessImmediatePaymentsAsync(
            CreateInvoice(), payments, periodId: null, CurrencyConsts.YER, 1m, DefaultUserId, _fixedNow);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("لا يتوافق محاسبياً");
    }

    // يفحص رفض تكرار نفس رقم المرجع داخل نفس الفاتورة على نفس الحساب وطريقة الدفع (حتى مع اختلاف المسافات أو حالة الأحرف)
    [Fact]
    public async Task ProcessImmediatePaymentsAsync_WhenDuplicateReferenceInsideSameInvoice_ShouldReturnFailure()
    {
        // Arrange
        var payments = new[]
        {
            new CreatePurchasePaymentItemDto(PaymentMethodConsts.BankTransfer, 4, 1_000m, "tr-100"),
            new CreatePurchasePaymentItemDto(PaymentMethodConsts.BankTransfer, 4, 2_000m, "  TR-100  ")
        };

        // Act
        var result = await _sut.ProcessImmediatePaymentsAsync(
            CreateInvoice(), payments, periodId: null, CurrencyConsts.YER, 1m, DefaultUserId, _fixedNow);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("مكرر في نفس الفاتورة");
    }

    // يفحص رفض رقم المرجع إذا كان مستخدماً مسبقاً في قاعدة البيانات على نفس الحساب وطريقة الدفع (بعد قص المسافات)
    [Fact]
    public async Task ProcessImmediatePaymentsAsync_WhenReferenceAlreadyExistsInDatabase_ShouldReturnFailure()
    {
        // Arrange
        var existingTx = new CashTransaction
        {
            MethodId = PaymentMethodConsts.BankTransfer,
            AccountId = 4,
            ReferenceNumber = "TR-777",
            IsActive = true
        };
        _cashRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>()))
            .ReturnsAsync((Expression<Func<CashTransaction, bool>> pred) => pred.Compile()(existingTx));

        var payments = new[] { new CreatePurchasePaymentItemDto(PaymentMethodConsts.BankTransfer, 4, 1_000m, "  TR-777  ") };

        // Act
        var result = await _sut.ProcessImmediatePaymentsAsync(
            CreateInvoice(), payments, periodId: null, CurrencyConsts.YER, 1m, DefaultUserId, _fixedNow);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("مستخدم مسبقاً");
    }

    // يفحص رفض الصرف إذا كان مجموع دفعتين من نفس الحساب باليمني يتجاوز الرصيد المتاح دون إنشاء حزمة دفع أو سندات
    [Fact]
    public async Task ProcessImmediatePaymentsAsync_WhenCombinedPaymentsFromSameAccountExceedBalance_ShouldReturnFailureWithoutAddingRecords()
    {
        // Arrange: رصيد البنك = 10,000 يمني. الدفعة1 = 6,000 والدفعة2 = 5,000 -> المجموع 11,000 > 10,000
        SetupAccountBalances(new Dictionary<int, decimal> { [4] = 10_000m });

        var payments = new[]
        {
            new CreatePurchasePaymentItemDto(PaymentMethodConsts.BankTransfer, 4, 6_000m, "TR-1"),
            new CreatePurchasePaymentItemDto(PaymentMethodConsts.BankTransfer, 4, 5_000m, "TR-2")
        };

        // Act
        var result = await _sut.ProcessImmediatePaymentsAsync(
            CreateInvoice(), payments, periodId: null, CurrencyConsts.YER, 1m, DefaultUserId, _fixedNow);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("10000").And.Contain("11000");
        _batchRepoMock.Verify(r => r.AddAsync(It.IsAny<PaymentBatch>()), Times.Never);
        _cashRepoMock.Verify(r => r.AddAsync(It.IsAny<CashTransaction>()), Times.Never);
    }

    #endregion

    #region 2. المسارات السعيدة (عملة أجنبية مع بنك بدون وردية + دفع مختلط مع الصندوق الرئيسي)

    // يفحص الصرف بعملة أجنبية (سعودي) من حساب بنكي مع PeriodId = null: التحقق من SupplierId في PaymentBatch وحفظ AmountYer باليمني و AllocatedAmount بعملة الفاتورة الأصلية
    [Fact]
    public async Task ProcessImmediatePaymentsAsync_WhenForeignCurrencyBankPaymentWithoutPeriod_ShouldSetSupplierIdAndAllocateInOriginalCurrency()
    {

        // Arrange: فاتورة للمورد رقم 42 بالريال السعودي (CurrencyId = 3، سعر الصرف = 140)، الدفعة 100 سعودي = 14,000 يمني
        const int sarCurrencyId = 3;
        SetupAccounts(new FinancialAccount { AccountId = 4, AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = sarCurrencyId, IsActive = true });
        var invoice = CreateInvoice(supplierId: 42, invoiceNumber: "PUR-0000015");

        var addedBatches = CaptureAddedBatches();
        var addedCashTxs = CaptureAddedCashTransactions();
        var addedAllocations = CaptureAddedAllocations();

        var payments = new[]
        {
            new CreatePurchasePaymentItemDto(PaymentMethodConsts.BankTransfer, AccountId: 4, Amount: 100m, ReferenceNumber: "  TR-500  ")
        };

        // Act
        var result = await _sut.ProcessImmediatePaymentsAsync(
            invoice, payments, periodId: null, currencyId: sarCurrencyId, exchangeRate: 140m, DefaultUserId, _fixedNow);

        // Assert: النتيجة
        result.IsSuccess.Should().BeTrue();

        // Assert: التحقق الصريح من PaymentBatch وربط SupplierId = invoice.SupplierId
        addedBatches.Should().ContainSingle();
        var batch = addedBatches[0];
        batch.SupplierId.Should().Be(42);
        batch.CustomerID.Should().BeNull();
        batch.PeriodID.Should().BeNull();
        batch.BatchType.Should().Be(BatchTypes.SupplierPayment);
        batch.BatchDate.Should().Be(_fixedNow);
        batch.Notes.Should().Contain("PUR-0000015");
        batch.CreatedBy.Should().Be(DefaultUserId);

        // Assert: التحقق من سند الصرف (CashTransaction)
        addedCashTxs.Should().ContainSingle();
        var tx = addedCashTxs[0];
        tx.PeriodId.Should().BeNull();
        tx.CurrencyId.Should().Be(sarCurrencyId);
        tx.MethodId.Should().Be(PaymentMethodConsts.BankTransfer);
        tx.AccountId.Should().Be(4);
        tx.PurchaseInvoice.Should().BeSameAs(invoice);
        tx.TransactionType.Should().Be(TransactionTypes.Purchase);
        tx.CashFlowDirection.Should().Be(CashFlowDirections.Out);
        tx.IsIncome.Should().BeFalse();
        tx.OriginalAmount.Should().Be(100m);
        tx.ExchangeRateUsed.Should().Be(140m);
        tx.AmountYer.Should().Be(14_000m);
        tx.ReferenceNumber.Should().Be("TR-500"); // مقصوص المسافات
        tx.PaymentBatch.Should().BeSameAs(batch);

        // Assert: التحقق من التخصيص بعملة الفاتورة الأصلية (100 سعودي وليس 14,000 يمني)
        addedAllocations.Should().ContainSingle();
        var alloc = addedAllocations[0];
        alloc.AllocatedAmount.Should().Be(100m);
        alloc.PurchaseInvoice.Should().BeSameAs(invoice);
        alloc.CashTransaction.Should().BeSameAs(tx);
        alloc.PaymentBatch.Should().BeSameAs(batch);
    }

    // يفحص الدفع المختلط (من الصندوق الرئيسي رقم 1 مع وردية مفتوحة + تحويل بنكي من الحساب 4) بإنشاء حزمة واحدة وسندي صرف وتخصيصين
    [Fact]
    public async Task ProcessImmediatePaymentsAsync_WhenMixedCashAndBankPaymentsWithOpenPeriod_ShouldCreateSingleBatchAndTwoTransactions()
    {
        // Arrange
        var invoice = CreateInvoice(supplierId: 99, invoiceNumber: "PUR-0000020");
        var addedBatches = CaptureAddedBatches();
        var addedCashTxs = CaptureAddedCashTransactions();
        var addedAllocations = CaptureAddedAllocations();

        var payments = new[]
        {
            new CreatePurchasePaymentItemDto(PaymentMethodConsts.Cash, SystemAccountConsts.MainCashAccountId, 20_000m),
            new CreatePurchasePaymentItemDto(PaymentMethodConsts.BankTransfer, 4, 30_000m, "TR-888")
        };

        // Act
        var result = await _sut.ProcessImmediatePaymentsAsync(
            invoice, payments, periodId: 5, CurrencyConsts.YER, 1m, DefaultUserId, _fixedNow);

        // Assert
        result.IsSuccess.Should().BeTrue();
        addedBatches.Should().ContainSingle();
        addedBatches[0].SupplierId.Should().Be(99);
        addedBatches[0].PeriodID.Should().Be(5);

        addedCashTxs.Should().HaveCount(2);
        addedCashTxs.Sum(t => t.AmountYer).Should().Be(50_000m);

        addedAllocations.Should().HaveCount(2);
        addedAllocations.Sum(a => a.AllocatedAmount).Should().Be(50_000m);
    }

    #endregion

    #region Helpers & Builders

    private void SetupDefaultPaymentMethods()
    {
        _paymentMethodCacheMock
            .Setup(c => c.GetActivePaymentMethodsAsync())
            .ReturnsAsync(new Dictionary<int, PaymentMethodCacheItem>
            {
                [PaymentMethodConsts.Cash] = new(RequiresReference: false, MethodName: "كاش"),
                [PaymentMethodConsts.BankTransfer] = new(RequiresReference: true, MethodName: "تحويل بنكي"),
                [PaymentMethodConsts.CreditCard] = new(RequiresReference: true, MethodName: "بطاقة شبكة")
            });
    }

    private void SetupAccounts(params FinancialAccount[] accounts) =>
        SetupProjectedGetAll(_financialAccountRepoMock, accounts);

    private void SetupAccountBalances(Dictionary<int, decimal> balances)
    {
        _financialAccountRepoMock
            .Setup(r => r.GetAccountBalancesAsync(It.IsAny<IEnumerable<int>>()))
            .ReturnsAsync(balances);

        balances.TryGetValue(SystemAccountConsts.MainCashAccountId, out decimal drawerBalance);
        _financialAccountRepoMock
            .Setup(r => r.GetPeriodCashDrawerBalanceAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(drawerBalance);
    }

    private List<PaymentBatch> CaptureAddedBatches()
    {
        var list = new List<PaymentBatch>();
        _batchRepoMock
            .Setup(r => r.AddAsync(It.IsAny<PaymentBatch>()))
            .Callback<PaymentBatch>(b => list.Add(b))
            .ReturnsAsync((PaymentBatch b) => b);
        return list;
    }

    private List<CashTransaction> CaptureAddedCashTransactions()
    {
        var list = new List<CashTransaction>();
        _cashRepoMock
            .Setup(r => r.AddAsync(It.IsAny<CashTransaction>()))
            .Callback<CashTransaction>(c => list.Add(c))
            .ReturnsAsync((CashTransaction c) => c);
        return list;
    }

    private List<PaymentAllocation> CaptureAddedAllocations()
    {
        var list = new List<PaymentAllocation>();
        _allocationRepoMock
            .Setup(r => r.AddAsync(It.IsAny<PaymentAllocation>()))
            .Callback<PaymentAllocation>(a => list.Add(a))
            .ReturnsAsync((PaymentAllocation a) => a);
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

    private static PurchaseInvoice CreateInvoice(int supplierId = 10, string invoiceNumber = "PUR-0000001") =>
        new()
        {
            SupplierId = supplierId,
            InvoiceNumber = invoiceNumber
        };

    #endregion
}