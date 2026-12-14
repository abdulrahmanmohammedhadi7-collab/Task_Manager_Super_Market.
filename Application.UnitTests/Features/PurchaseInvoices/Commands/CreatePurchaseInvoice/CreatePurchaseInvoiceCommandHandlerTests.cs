using System.Linq.Expressions;
using Application.Common.Models;
using Application.DTOs.PurchaseInvoices;
using Application.Features.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.PurchaseInvoices.Commands.CreatePurchaseInvoice;

public class CreatePurchaseInvoiceCommandHandlerTests
{
    private readonly Mock<IGenericRepository<PurchaseInvoice>> _invoiceRepoMock;
    private readonly Mock<IGenericRepository<PurchaseInvoiceType>> _invoiceTypeRepoMock;
    private readonly Mock<IGenericRepository<Supplier>> _supplierRepoMock;
    private readonly Mock<ILocationRepository> _locationRepoMock;
    private readonly Mock<IGenericRepository<Currency>> _currencyRepoMock;
    private readonly Mock<IGenericRepository<Period>> _periodRepoMock;
    private readonly Mock<IExchangeRateCacheService> _exchangeRateCacheMock;
    private readonly Mock<IPurchasePricingService> _pricingServiceMock;
    private readonly Mock<IPurchaseInventoryService> _inventoryServiceMock;
    private readonly Mock<IPurchasePaymentService> _paymentServiceMock;
    private readonly Mock<ISequenceGenerator> _sequenceGeneratorMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;

    private readonly CreatePurchaseInvoiceCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 25, 19, 0, 0);
    private const int DefaultUserId = 7;

    public CreatePurchaseInvoiceCommandHandlerTests()
    {
        _invoiceRepoMock = new Mock<IGenericRepository<PurchaseInvoice>>();
        _invoiceTypeRepoMock = new Mock<IGenericRepository<PurchaseInvoiceType>>();
        _supplierRepoMock = new Mock<IGenericRepository<Supplier>>();
        _locationRepoMock = new Mock<ILocationRepository>();
        _currencyRepoMock = new Mock<IGenericRepository<Currency>>();
        _periodRepoMock = new Mock<IGenericRepository<Period>>();
        _exchangeRateCacheMock = new Mock<IExchangeRateCacheService>();
        _pricingServiceMock = new Mock<IPurchasePricingService>();
        _inventoryServiceMock = new Mock<IPurchaseInventoryService>();
        _paymentServiceMock = new Mock<IPurchasePaymentService>();
        _sequenceGeneratorMock = new Mock<ISequenceGenerator>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        // تجهيز الحالة السعيدة الافتراضية
        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        SetupExistingInvoiceNumber(null);
        SetupInvoiceTypeExists(true);
        SetupSupplierExists(true);
        SetupLocationExists(true);
        SetupCurrencies(
            new Currency { CurrencyId = CurrencyConsts.YER, IsActive = true, IsBase = true },
            new Currency { CurrencyId = 3, IsActive = true, IsBase = false }); // سعودي
        SetupPeriods(new Period { PeriodId = 5, IsActive = true, IsClosed = false, OpenedByUserId = DefaultUserId });
        SetupExchangeRates(new Dictionary<int, decimal> { [3] = 140m });
        SetupSequence("PUR-0000001");
        SetupPricingSuccess(CreateCalculationResult(PaymentStatusConsts.Credit));
        SetupPaymentSuccess();

        _sut = new CreatePurchaseInvoiceCommandHandler(
            _invoiceRepoMock.Object,
            _invoiceTypeRepoMock.Object,
            _supplierRepoMock.Object,
            _locationRepoMock.Object,
            _currencyRepoMock.Object,
            _periodRepoMock.Object,
            _exchangeRateCacheMock.Object,
            _pricingServiceMock.Object,
            _inventoryServiceMock.Object,
            _paymentServiceMock.Object,
            _sequenceGeneratorMock.Object,
            _dateTimeMock.Object,
            _userMock.Object,
            _unitOfWorkMock.Object);
    }

    #region 1. الحماية الأولية، Idempotency، الروابط الأب، وسعر الصرف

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

    // يفحص إرجاع رقم الفاتورة المسجلة مسبقاً بنجاح وملاحظة عند تكرار IdempotencyKey دون فتح Transaction
    [Fact]
    public async Task Handle_WhenIdempotencyKeyAlreadyExists_ShouldReturnSuccessWithNoteWithoutOpeningTransaction()
    {
        // Arrange
        SetupExistingInvoiceNumber("PUR-0000500");

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("PUR-0000500");
        result.WasAlreadyInRequestedState.Should().BeTrue();
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص رفض الفاتورة إذا كان نوع الفاتورة أو المورد أو موقع الاستلام أو العملة غير موجود أو معطلاً
    [Theory]
    [InlineData(false, true, true, true, "نوع فاتورة")]
    [InlineData(true, false, true, true, "المورد")]
    [InlineData(true, true, false, true, "موقع/مخزن")]
    [InlineData(true, true, true, false, "العملة")]
    public async Task Handle_WhenMasterDataEntityIsMissingOrInactive_ShouldReturn400Failure(
        bool hasType, bool hasSupplier, bool hasLocation, bool hasCurrency, string expectedError)
    {
        // Arrange
        SetupInvoiceTypeExists(hasType);
        SetupSupplierExists(hasSupplier);
        SetupLocationExists(hasLocation);
        if (!hasCurrency) SetupCurrencies();

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain(expectedError);
    }

    // يفحص جلب سعر الصرف تلقائياً من الكاش عند عدم تمريره لعملة أجنبية، ورفض العملية إذا لم يوجد سعر مفعل في الكاش
    [Fact]
    public async Task Handle_WhenForeignCurrencyWithoutManualRateAndCacheIsMissingRate_ShouldReturn400Failure()
    {
        // Arrange
        SetupExchangeRates(new Dictionary<int, decimal>());
        var command = CreateValidCommand() with { CurrencyId = 3, ExchangeRate = null };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("لا يوجد سعر صرف مفعل");
    }

    // يفحص استخدام سعر الصرف المُدخل يدوياً للعملة الأجنبية دون استدعاء كاش أسعار الصرف
    [Fact]
    public async Task Handle_WhenForeignCurrencyWithManualExchangeRate_ShouldUseManualRateWithoutCallingCache()
    {
        // Arrange
        var command = CreateValidCommand() with { CurrencyId = 3, ExchangeRate = 145m };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _exchangeRateCacheMock.Verify(c => c.GetActiveRatesAsync(), Times.Never);
        _pricingServiceMock.Verify(p => p.CalculateTotalsAsync(command.Items, It.IsAny<IReadOnlyList<CreatePurchasePaymentItemDto>>(), 145m), Times.Once);
    }

    #endregion

    #region 2. قواعد الوردية والصندوق الرئيسي (Account 1 vs البنوك/الخزينة)

    // يفحص رفض الفاتورة إذا تم إرسال PeriodId يساوي صفراً أو سالباً لمنع خطأ Foreign Key
    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public async Task Handle_WhenPeriodIdIsZeroOrNegative_ShouldReturn400Failure(int invalidPeriodId)
    {
        // Arrange
        var command = CreateValidCommand() with { PeriodId = invalidPeriodId };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("رقم الوردية");
    }

    // يفحص اشتراط وجود وردية مفتوحة عند وجود دفعة من الصندوق الرئيسي (حساب رقم 1)
    [Fact]
    public async Task Handle_WhenMainCashDrawerPaymentWithoutPeriodId_ShouldReturn400Failure()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            PeriodId = null,
            Payments = new[] { new CreatePurchasePaymentItemDto(PaymentMethodConsts.Cash, SystemAccountConsts.MainCashAccountId, 5_000m) }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("وردية مفتوحة");
    }

    // يفحص منع الصرف من الصندوق الرئيسي رقم 1 على وردية مفتوحة تخص كاشيراً آخر برمز 403
    [Fact]
    public async Task Handle_WhenMainCashDrawerPaymentOnAnotherCashiersPeriod_ShouldReturn403Failure()
    {
        // Arrange: الوردية 5 مملوكة للموظف 99 بينما المستخدم الحالي 7
        SetupPeriods(new Period { PeriodId = 5, IsActive = true, IsClosed = false, OpenedByUserId = 99 });

        var command = CreateValidCommand() with
        {
            PeriodId = 5,
            Payments = new[] { new CreatePurchasePaymentItemDto(PaymentMethodConsts.Cash, SystemAccountConsts.MainCashAccountId, 5_000m) }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(403);
        result.ErrorMessage.Should().Contain("تخص كاشيراً آخر");
    }

    // يفحص السماح بالدفع من البنك (حساب 4) مع PeriodId = null دون الحاجة لاستعلام جدول الورديات
    [Fact]
    public async Task Handle_WhenBankPaymentWithNullPeriodId_ShouldSucceedWithoutQueryingPeriodRepo()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            PeriodId = null,
            Payments = new[] { new CreatePurchasePaymentItemDto(PaymentMethodConsts.BankTransfer, 4, 5_000m, "TR-1") }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        _periodRepoMock.Verify(
            r => r.GetAsync(It.IsAny<Expression<Func<Period, bool>>>(), It.IsAny<Expression<Func<Period, It.IsAnyType>>>()),
            Times.Never);
    }

    #endregion

    #region 3. تنسيق الخدمات، Rollback، المسار السعيد، ومعالجة التزامن

    // يفحص تمرير رسالة الخطأ الحقيقية (ErrorMessage) ورمز الحالة من خدمة التسعير عند فشلها دون فتح الترانزاكشن (اختبار للإصلاح الحرج #1)
    [Fact]
    public async Task Handle_WhenPricingServiceFails_ShouldPropagateExactErrorMessageWithoutOpeningTransaction()
    {
        // Arrange
        _pricingServiceMock
            .Setup(p => p.CalculateTotalsAsync(It.IsAny<IReadOnlyList<CreatePurchaseInvoiceItemDto>>(), It.IsAny<IReadOnlyList<CreatePurchasePaymentItemDto>?>(), It.IsAny<decimal>()))
            .ReturnsAsync(Result<PurchaseCalculationResult>.Failure("إحدى وحدات الأصناف المحددة غير موجودة.", 404));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
        result.ErrorMessage.Should().Be("إحدى وحدات الأصناف المحددة غير موجودة."); // لم تُبتلع الرسالة!
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص عمل Rollback وتمرير رسالة الخطأ الحقيقية من خدمة الدفع عند فشلها وعدم اعتماد Commit
    [Fact]
    public async Task Handle_WhenPaymentServiceFails_ShouldRollbackAndPropagateExactErrorMessage()
    {
        // Arrange
        _paymentServiceMock
            .Setup(p => p.ProcessImmediatePaymentsAsync(
                It.IsAny<PurchaseInvoice>(), It.IsAny<IReadOnlyList<CreatePurchasePaymentItemDto>>(),
                It.IsAny<int?>(), It.IsAny<int>(), It.IsAny<decimal>(), It.IsAny<int>(), It.IsAny<DateTime>()))
            .ReturnsAsync(Result<bool>.Failure("الرصيد المتاح في الحساب المالي لا يكفي.", 400));

        var command = CreateValidCommand() with
        {
            Payments = new[] { new CreatePurchasePaymentItemDto(PaymentMethodConsts.BankTransfer, 4, 5_000m, "TR-1") }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Be("الرصيد المتاح في الحساب المالي لا يكفي.");

        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص المسار السعيد لفاتورة آجلة بالكامل: إنشاء رأس الفاتورة بقص المسافات، استدعاء خدمة المخزون، عدم استدعاء خدمة الدفع، والاعتماد برمز 201
    [Fact]
    public async Task Handle_WhenValidCreditInvoice_ShouldCreateInvoiceApplyInventorySkipPaymentsAndCommitWith201()
    {
        // Arrange
        PurchaseInvoice? savedInvoice = null;
        _invoiceRepoMock
            .Setup(r => r.AddAsync(It.IsAny<PurchaseInvoice>()))
            .Callback<PurchaseInvoice>(inv => savedInvoice = inv)
            .ReturnsAsync((PurchaseInvoice inv) => inv);

        var command = CreateValidCommand() with
        {
            SupplierInvoiceNo = "  SUP-777  ",
            Notes = "  شحنة صباحية  ",
            Payments = null
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be("PUR-0000001");

        savedInvoice.Should().NotBeNull();
        savedInvoice!.InvoiceNumber.Should().Be("PUR-0000001");
        savedInvoice.SupplierInvoiceNo.Should().Be("SUP-777");
        savedInvoice.Notes.Should().Be("شحنة صباحية");
        savedInvoice.TotalAmount.Should().Be(5_000m);
        savedInvoice.PaymentStatusId.Should().Be(PaymentStatusConsts.Credit);
        savedInvoice.InvoiceDate.Should().Be(_fixedNow);
        savedInvoice.CreatedBy.Should().Be(DefaultUserId);

        _inventoryServiceMock.Verify(i => i.ApplyInventoryAndCostingAsync(
            savedInvoice, It.IsAny<IReadOnlyList<ProcessedPurchaseItem>>(), command.LocationId, DefaultUserId, _fixedNow), Times.Once);

        _paymentServiceMock.Verify(p => p.ProcessImmediatePaymentsAsync(
            It.IsAny<PurchaseInvoice>(), It.IsAny<IReadOnlyList<CreatePurchasePaymentItemDto>>(),
            It.IsAny<int?>(), It.IsAny<int>(), It.IsAny<decimal>(), It.IsAny<int>(), It.IsAny<DateTime>()), Times.Never);

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص عمل Rollback وإرجاع 500 عند حدوث استثناء مفاجئ أثناء الحفظ دون وجود فاتورة متزامنة
    [Fact]
    public async Task Handle_WhenUnexpectedExceptionOccurs_ShouldRollbackAndReturn500()
    {
        // Arrange
        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("SQL Timeout"));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(500);
        result.ErrorMessage.Should().Contain("SQL Timeout");
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    // يفحص التعافي من سباق التزامن (Concurrency): عند حدوث استثناء ووجود الفاتورة محفوظة بنفس IdempotencyKey يرجع رقمها بنجاح مع ملاحظة
    [Fact]
    public async Task Handle_WhenConcurrentIdempotencyRaceOccurs_ShouldRollbackAndReturnExistingInvoiceNumberWithNote()
    {
        // Arrange
        _invoiceRepoMock
            .SetupSequence(r => r.GetAsync(
                It.IsAny<Expression<Func<PurchaseInvoice, bool>>>(),
                It.IsAny<Expression<Func<PurchaseInvoice, string>>>()))
            .ReturnsAsync((string?)null)
            .ReturnsAsync("PUR-0000999");

        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("UNIQUE KEY violation"));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("PUR-0000999");
        result.WasAlreadyInRequestedState.Should().BeTrue();
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    #endregion

    #region Helpers & Builders

    private void SetupExistingInvoiceNumber(string? invoiceNo) =>
        _invoiceRepoMock
            .Setup(r => r.GetAsync(
                It.IsAny<Expression<Func<PurchaseInvoice, bool>>>(),
                It.IsAny<Expression<Func<PurchaseInvoice, string>>>()))
            .ReturnsAsync(invoiceNo);

    private void SetupInvoiceTypeExists(bool exists) =>
        _invoiceTypeRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<PurchaseInvoiceType, bool>>>()))
            .ReturnsAsync(exists);

    private void SetupSupplierExists(bool exists) =>
        _supplierRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>()))
            .ReturnsAsync(exists);

    private void SetupLocationExists(bool exists) =>
        _locationRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Location, bool>>>()))
            .ReturnsAsync(exists);

    private void SetupCurrencies(params Currency[] currencies) =>
        SetupProjectedGet(_currencyRepoMock, currencies);

    private void SetupPeriods(params Period[] periods) =>
        SetupProjectedGet(_periodRepoMock, periods);

    private void SetupExchangeRates(Dictionary<int, decimal> rates) =>
        _exchangeRateCacheMock.Setup(c => c.GetActiveRatesAsync()).ReturnsAsync(rates);

    private void SetupSequence(string invoiceNo) =>
        _sequenceGeneratorMock
            .Setup(s => s.GetNextPurchaseInvoiceNumberAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(invoiceNo);

    private void SetupPricingSuccess(PurchaseCalculationResult calc) =>
        _pricingServiceMock
            .Setup(p => p.CalculateTotalsAsync(
                It.IsAny<IReadOnlyList<CreatePurchaseInvoiceItemDto>>(),
                It.IsAny<IReadOnlyList<CreatePurchasePaymentItemDto>?>(),
                It.IsAny<decimal>()))
            .ReturnsAsync(Result<PurchaseCalculationResult>.Success(calc));

    private void SetupPaymentSuccess() =>
        _paymentServiceMock
            .Setup(p => p.ProcessImmediatePaymentsAsync(
                It.IsAny<PurchaseInvoice>(), It.IsAny<IReadOnlyList<CreatePurchasePaymentItemDto>>(),
                It.IsAny<int?>(), It.IsAny<int>(), It.IsAny<decimal>(), It.IsAny<int>(), It.IsAny<DateTime>()))
            .ReturnsAsync(Result<bool>.Success(true));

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

    private static PurchaseCalculationResult CreateCalculationResult(int paymentStatusId) =>
        new(
            TotalDiscountOriginal: 0m,
            TotalTaxOriginal: 0m,
            TotalAmountOriginal: 5_000m,
            PaymentStatusId: paymentStatusId,
            ProcessedItems: new[]
            {
                new ProcessedPurchaseItem(1, 10, "منتج", 1m, 10m, 0m, 10m, 500m, 0m, 0m, null, 0m, 5_000m, 0m, 5_000m, 500m)
            });

    private static CreatePurchaseInvoiceCommand CreateValidCommand() =>
        new(
            IdempotencyKey: Guid.NewGuid(),
            InvoiceTypeId: 1,
            SupplierId: 10,
            LocationId: 1,
            CurrencyId: CurrencyConsts.YER,
            ExchangeRate: 1m,
            PeriodId: null,
            SupplierInvoiceNo: "SUP-001",
            Notes: "فاتورة مشتريات",
            Items: new[] { new CreatePurchaseInvoiceItemDto(1, 10m, 0m, 500m, 0m, 0m) },
            Payments: null);

    #endregion
}