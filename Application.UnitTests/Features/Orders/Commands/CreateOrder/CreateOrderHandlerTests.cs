using System.Linq.Expressions;
using Application.Common.Models;
using Application.DTOs.Application.Features.Orders.DTOs;
using Application.DTOs.Orders;
using Application.Features.Orders.Commands.CreateOrder;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Orders.Commands.CreateOrder;

public class CreateOrderHandlerTests
{
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<IGenericRepository<Period>> _periodRepoMock;
    private readonly Mock<IGenericRepository<Order>> _orderRepoMock;
    private readonly Mock<ICustomerRepository> _customerRepoMock;
    private readonly Mock<ICurrentUserService> _currentUserMock;
    private readonly Mock<IPricingAndTaxService> _pricingServiceMock;
    private readonly Mock<IOrderQueries> _orderQueriesMock;
    private readonly Mock<IPromotionService> _promotionServiceMock;
    private readonly Mock<ISequenceGenerator> _sequenceGeneratorMock;
    private readonly Mock<IExchangeRateCacheService> _exchangeRateCacheMock;
    private readonly Mock<IPaymentProcessingService> _paymentServiceMock;
    private readonly Mock<IInventoryService> _inventoryServiceMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;

    private readonly CreateOrderHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 25, 18, 0, 0);
    private const int DefaultCashierId = 7;
    private const int DefaultPeriodId = 5;
    private const int DefaultLocationId = 3;

    public CreateOrderHandlerTests()
    {
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _periodRepoMock = new Mock<IGenericRepository<Period>>();
        _orderRepoMock = new Mock<IGenericRepository<Order>>();
        _customerRepoMock = new Mock<ICustomerRepository>();
        _currentUserMock = new Mock<ICurrentUserService>();
        _pricingServiceMock = new Mock<IPricingAndTaxService>();
        _orderQueriesMock = new Mock<IOrderQueries>();
        _promotionServiceMock = new Mock<IPromotionService>();
        _sequenceGeneratorMock = new Mock<ISequenceGenerator>();
        _exchangeRateCacheMock = new Mock<IExchangeRateCacheService>();
        _paymentServiceMock = new Mock<IPaymentProcessingService>();
        _inventoryServiceMock = new Mock<IInventoryService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        // تجهيز الحالة السعيدة الافتراضية ليكون كل اختبار يغير فقط ما يريد اختباره
        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _currentUserMock.Setup(u => u.UserId).Returns(DefaultCashierId);

        SetupExistingOrderReceipt(null); // لا يوجد تكرار افتراضياً
        SetupPeriods(CreateOpenPeriod(DefaultPeriodId, DefaultCashierId, DefaultLocationId));
        SetupCustomers(new Customer { CustomerId = 10, IsActive = true, CreditLimit = 50_000m });
        SetupExchangeRates(new Dictionary<int, decimal> { [2] = 530m });
        SetupSequenceNumber("INV-0000001");

        var defaultEnriched = new List<EnrichedItemDto> { CreateEnrichedItem(unitId: 1, qty: 2m) };
        SetupEnrichedItems(defaultEnriched);
        SetupPromotionSuccess(defaultEnriched);
        SetupPricingSuccess(CreateOrderCalculationResult());
        SetupPaymentSuccess(PaymentStatusConsts.Paid);
        SetupInventorySuccess();

        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _sut = new CreateOrderHandler(
            _unitOfWorkMock.Object,
            _periodRepoMock.Object,
            _orderRepoMock.Object,
            _customerRepoMock.Object,
            _currentUserMock.Object,
            _pricingServiceMock.Object,
            _orderQueriesMock.Object,
            _promotionServiceMock.Object,
            _sequenceGeneratorMock.Object,
            _exchangeRateCacheMock.Object,
            _paymentServiceMock.Object,
            _inventoryServiceMock.Object,
            _dateTimeMock.Object);
    }

    #region 1. حماية التكرار (Idempotency Check)

    // يفحص إرجاع رقم الفاتورة السابقة مع ملاحظة (WasAlreadyInRequestedState = true) وعدم فتح Transaction إذا كان IdempotencyKey موجوداً مسبقاً
    [Fact]
    public async Task Handle_WhenIdempotencyKeyAlreadyExists_ShouldReturnSuccessWithNoteWithoutOpeningTransaction()
    {
        // Arrange
        SetupExistingOrderReceipt("INV-0000999");
        var command = CreateValidCommand();

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("INV-0000999");
        result.WasAlreadyInRequestedState.Should().BeTrue();

        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        _orderRepoMock.Verify(r => r.AddAsync(It.IsAny<Order>()), Times.Never);
    }

    #endregion

    #region 2. التحقق من السلة والوردية والعميل

    // يفحص رفض الطلب مباشرة إذا كانت قائمة الأصناف فارغة حتى لو استُدعي الهاندلر بدون Validator
    [Fact]
    public async Task Handle_WhenDetailsIsEmpty_ShouldReturnFailure()
    {
        // Arrange
        var command = CreateValidCommand() with { Details = new List<CreateOrderDetailCommand>() };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("سلة المشتريات فارغة");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص رفض البيع إذا كانت الوردية غير موجودة أو مغلقة أو غير نشطة
    [Theory]
    [InlineData(false, false, false)] // غير موجودة أصلاً
    [InlineData(true, true, true)]    // مغلقة (IsClosed = true)
    [InlineData(true, false, false)]  // معطلة (IsActive = false)
    public async Task Handle_WhenPeriodNotFoundOrClosedOrInactive_ShouldReturnFailure(
        bool exists, bool isClosed, bool isActive)
    {
        // Arrange
        if (exists)
            SetupPeriods(CreateOpenPeriod(DefaultPeriodId, DefaultCashierId, DefaultLocationId, isClosed, isActive));
        else
            SetupPeriods(); // فارغ

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("وردية العمل المحددة غير صالحة");
    }

    // يفحص منع الكاشير من البيع على وردية مفتوحة تخص موظفاً آخر
    [Fact]
    public async Task Handle_WhenPeriodBelongsToAnotherCashier_ShouldReturnFailure()
    {
        // Arrange: الوردية مفتوحة للموظف 99 بينما الكاشير الحالي هو 7
        SetupPeriods(CreateOpenPeriod(DefaultPeriodId, openedByUserId: 99, DefaultLocationId));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("تخص موظفاً آخر");
    }

    // يفحص رفض البيع إذا كان العميل المحدد غير موجود أو حسابه موقوف
    [Theory]
    [InlineData(false)] // غير موجود
    [InlineData(true)]  // موقوف
    public async Task Handle_WhenCustomerNotFoundOrInactive_ShouldReturnFailure(bool existsButInactive)
    {
        // Arrange
        if (existsButInactive)
            SetupCustomers(new Customer { CustomerId = 10, IsActive = false, CreditLimit = 50_000m });
        else
            SetupCustomers();

        var command = CreateValidCommand() with { CustomerId = 10 };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("غير موجود أو حسابه موقوف");
    }

    // يفحص رفض الفاتورة الآجلة (دين كامل بدون دفعات) لعميل سقفه الائتماني يساوي صفراً
    [Fact]
    public async Task Handle_WhenFullCreditAndCustomerCreditLimitIsZero_ShouldReturnFailure()
    {
        // Arrange
        SetupCustomers(new Customer { CustomerId = 10, IsActive = true, CreditLimit = 0m });
        var command = CreateValidCommand() with { CustomerId = 10, Payments = null };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("غير مصرح له بالتعامل الآجل");
    }

    // يفحص رفض الفاتورة الآجلة (بدون دفعات) لزبون عابر غير مسجل
    [Fact]
    public async Task Handle_WhenFullCreditForWalkInCustomer_ShouldReturnFailure()
    {
        // Arrange
        var command = CreateValidCommand() with { CustomerId = null, Payments = null };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("زبون عابر");
    }

    #endregion

    #region 3. دمج الأصناف المكررة، فحص توفر الوحدات، وأسعار الصرف

    // يفحص دمج الأسطر المكررة لنفس رقم الوحدة (UnitId) بجمع كمياتها قبل استدعاء IOrderQueries
    [Fact]
    public async Task Handle_WhenDuplicateUnitIdsInRequest_ShouldMergeQuantitiesBeforeQuerying()
    {
        // Arrange: نفس الوحدة (1) مرسلة مرتين بكمية 2 ثم 3 -> يجب أن تُدمج لتصبح كمية 5
        IEnumerable<CreateOrderDetailCommand>? capturedDetails = null;
        _orderQueriesMock
            .Setup(q => q.GetEnrichedItemsAsync(It.IsAny<IEnumerable<CreateOrderDetailCommand>>()))
            .Callback<IEnumerable<CreateOrderDetailCommand>>(d => capturedDetails = d.ToList())
            .ReturnsAsync(new List<EnrichedItemDto> { CreateEnrichedItem(unitId: 1, qty: 5m) });

        var command = CreateValidCommand() with
        {
            Details = new List<CreateOrderDetailCommand>
            {
                new(UnitId: 1, Quantity: 2m),
                new(UnitId: 1, Quantity: 3m)
            }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        capturedDetails.Should().ContainSingle();
        capturedDetails!.First().UnitId.Should().Be(1);
        capturedDetails!.First().Quantity.Should().Be(5m);
    }

    // يفحص رفض الفاتورة وذكر أرقام الوحدات المفقودة إذا كان أحد الأصناف موقوفاً أو غير موجود في قاعدة البيانات
    [Fact]
    public async Task Handle_WhenSomeRequestedUnitsAreMissingOrInactive_ShouldReturnFailureListingMissingIds()
    {
        // Arrange: طلبنا الوحدتين 1 و 99 لكن الداتا بيز أرجعت الوحدة 1 فقط
        SetupEnrichedItems(new List<EnrichedItemDto> { CreateEnrichedItem(unitId: 1, qty: 1m) });

        var command = CreateValidCommand() with
        {
            Details = new List<CreateOrderDetailCommand>
            {
                new(UnitId: 1, Quantity: 1m),
                new(UnitId: 99, Quantity: 2m)
            }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("99");
    }

    // يفحص رفض الفاتورة عند وجود عملة أجنبية في الأصناف بينما كاش أسعار الصرف فارغ
    [Fact]
    public async Task Handle_WhenForeignCurrencyRequiredAndExchangeRatesCacheIsEmpty_ShouldReturnFailure()
    {
        // Arrange
        SetupEnrichedItems(new List<EnrichedItemDto> { CreateEnrichedItem(unitId: 1, qty: 1m, currencyId: 2) });
        SetupExchangeRates(new Dictionary<int, decimal>());

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("لا توجد أسعار صرف مفعلة");
    }

    // يفحص رفض الفاتورة إذا كانت العملة الأجنبية في المدفوعات غير موجودة في القاموس أو سعرها صفر
    [Theory]
    [InlineData(false, 0)] // غير موجودة في القاموس
    [InlineData(true, 0)]  // سعرها صفر
    public async Task Handle_WhenForeignCurrencyInPaymentsHasMissingOrInvalidRate_ShouldReturnFailure(
        bool hasKey, decimal rate)
    {
        // Arrange
        const int sarCurrencyId = 3;
        var rates = new Dictionary<int, decimal> { [2] = 530m };
        if (hasKey) rates[sarCurrencyId] = rate;
        SetupExchangeRates(rates);

        var command = CreateValidCommand() with
        {
            Payments = new List<CreateOrderPaymentCommand>
            {
                new(PaymentMethodConsts.Cash, 1, sarCurrencyId, 10m, null, null)
            }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("3");
    }

    // يفحص نجاح الفاتورة حتى لو كان كاش أسعار الصرف فارغاً طالما كل الأصناف والمدفوعات بالريال اليمني
    [Fact]
    public async Task Handle_WhenAllCurrenciesAreYERAndExchangeRatesCacheIsEmpty_ShouldSucceed()
    {
        // Arrange
        SetupExchangeRates(new Dictionary<int, decimal>());

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("INV-0000001");
    }

    #endregion

    #region 4. فشل محركات الحساب قبل الـ Transaction

    // يفحص التوقف وإرجاع الخطأ دون فتح Transaction إذا فشلت خدمة العروض (PromotionService)
    [Fact]
    public async Task Handle_WhenPromotionServiceFails_ShouldReturnFailureWithoutBeginningTransaction()
    {
        // Arrange
        _promotionServiceMock
            .Setup(s => s.ApplyPromotionsAsync(It.IsAny<List<EnrichedItemDto>>(), It.IsAny<Dictionary<int, decimal>>()))
            .ReturnsAsync(Result<List<EnrichedItemDto>>.Failure("قاعدة العرض غير صالحة"));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("قاعدة العرض غير صالحة");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص التوقف وإرجاع الخطأ دون فتح Transaction إذا فشلت خدمة التسعير والضرائب (PricingAndTaxService)
    [Fact]
    public async Task Handle_WhenPricingAndTaxServiceFails_ShouldReturnFailureWithoutBeginningTransaction()
    {
        // Arrange
        _pricingServiceMock
            .Setup(s => s.CalculateTotalsAsync(It.IsAny<List<EnrichedItemDto>>(), It.IsAny<Dictionary<int, decimal>>()))
            .ReturnsAsync(Result<OrderCalculationResult>.Failure("صنف غير مسعّر"));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("صنف غير مسعّر");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region 5. إدارة الـ Transaction: الفشل مع Rollback، المسار السعيد، ومعالجة التزامن

    // يفحص عمل Rollback فوراً وعدم استدعاء خدمة المخزون أو Commit إذا فشلت خدمة الدفع (مثل تجاوز السقف الائتماني)
    [Fact]
    public async Task Handle_WhenPaymentProcessingFails_ShouldRollbackAndNotCallInventoryOrCommit()
    {
        // Arrange
        _paymentServiceMock
            .Setup(p => p.ProcessPaymentsAsync(
                It.IsAny<int>(), It.IsAny<decimal>(), It.IsAny<IReadOnlyList<CreateOrderPaymentCommand>?>(),
                It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int?>(), It.IsAny<string>(), It.IsAny<Dictionary<int, decimal>>()))
            .ReturnsAsync(Result<PaymentProcessingResult>.Failure("تجاوز السقف الائتماني"));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("تجاوز السقف الائتماني");

        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        _inventoryServiceMock.Verify(
            i => i.DeductStockForSaleAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<List<ProcessedOrderItem>>()),
            Times.Never);
    }

    // يفحص عمل Rollback فوراً وعدم اعتماد الـ Commit إذا فشلت خدمة خصم المخزون (مثل نقص الرصيد)
    [Fact]
    public async Task Handle_WhenInventoryDeductionFails_ShouldRollbackAndNotCommit()
    {
        // Arrange
        _inventoryServiceMock
            .Setup(i => i.DeductStockForSaleAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<List<ProcessedOrderItem>>()))
            .ReturnsAsync(Result<bool>.Failure("الرصيد غير كافٍ"));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Be("الرصيد غير كافٍ");

        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص المسار السعيد الكامل: حفظ الفاتورة وتفاصيلها ولقطاتها، تحديث حالة الدفع، خصم المخزون من فرع الوردية الصحيح، واعتماد الـ Commit
    [Fact]
    public async Task Handle_WhenValidRequest_ShouldCreateOrderDetailsUpdatePaymentStatusDeductInventoryAndCommit()
    {
        // Arrange: محاكاة توليد OrderId = 777 من EF Core عند AddAsync
        Order? savedOrder = null;
        _orderRepoMock
            .Setup(r => r.AddAsync(It.IsAny<Order>()))
            .Callback<Order>(o =>
            {
                o.OrderId = 777;
                savedOrder = o;
            })
            .ReturnsAsync((Order o) => o);

        SetupPaymentSuccess(PaymentStatusConsts.Partial);
        var command = CreateValidCommand();

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert: النتيجة
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("INV-0000001");

        // Assert: رأس الفاتورة وتحديث PaymentStatusId بعد خدمة الدفع
        savedOrder.Should().NotBeNull();
        savedOrder!.ReceiptNumber.Should().Be("INV-0000001");
        savedOrder.IdempotencyKey.Should().Be(command.IdempotencyKey);
        savedOrder.OrderDate.Should().Be(_fixedNow);
        savedOrder.PeriodId.Should().Be(DefaultPeriodId);
        savedOrder.TotalAmountYer.Should().Be(1150m);
        savedOrder.TotalCostYER.Should().Be(700m);
        savedOrder.TaxAmount.Should().Be(150m);
        savedOrder.DiscountAmount.Should().Be(0m);
        savedOrder.PaymentStatusId.Should().Be(PaymentStatusConsts.Partial);
        savedOrder.CreatedBy.Should().Be(DefaultCashierId);

        // Assert: تفاصيل الفاتورة واللقطات التاريخية
        savedOrder.OrderDetails.Should().ContainSingle();
        var detail = savedOrder.OrderDetails.First();
        detail.UnitId.Should().Be(1);
        detail.Quantity.Should().Be(2m);
        detail.UnitPrice.Should().Be(500m);
        detail.UnitCostSnapshot.Should().Be(350m);
        detail.PiecesPerUnitSnapshot.Should().Be(1m);
        detail.TaxAmountYer.Should().Be(150m);
        detail.SubTotalBaseYer.Should().Be(1150m);
        detail.ProfitAmountYER.Should().Be(300m);

        // Assert: تمرير OrderId و LocationId الصحيحين لخدمات الدفع والمخزون واعتماد Transaction
        _paymentServiceMock.Verify(p => p.ProcessPaymentsAsync(
            777, 1150m, command.Payments, DefaultPeriodId, DefaultCashierId, command.CustomerId,
            It.IsAny<string>(), It.IsAny<Dictionary<int, decimal>>()), Times.Once);

        _inventoryServiceMock.Verify(i => i.DeductStockForSaleAsync(
            777, DefaultLocationId, DefaultCashierId, It.IsAny<List<ProcessedOrderItem>>()), Times.Once);

        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص عمل Rollback وإرجاع خطأ 500 عند حدوث استثناء مفاجئ أثناء الحفظ مع عدم وجود فاتورة متزامنة
    [Fact]
    public async Task Handle_WhenUnexpectedExceptionOccursAndNoConcurrentOrderExists_ShouldRollbackAndReturn500()
    {
        // Arrange
        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("SQL Timeout"));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(500);
        result.ErrorMessage.Should().Contain("SQL Timeout");

        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص التعافي من سباق التزامن (Concurrency Race): عند رمي استثناء ووجود الفاتورة محفوظة بنفس IdempotencyKey يرجع رقمها بنجاح مع ملاحظة
    [Fact]
    public async Task Handle_WhenExceptionOccursDueToConcurrentIdempotencyRace_ShouldRollbackAndReturnExistingReceiptWithNote()
    {
        // Arrange:
        // البحث الأول قبل الـ Transaction يرجع null، ثم يحدث استثناء Unique Key،
        // ثم البحث الثاني داخل catch يجد الفاتورة التي حفظها الطلب المتزامن الآخر!
        _orderRepoMock
            .SetupSequence(r => r.GetAsync(
                It.IsAny<Expression<Func<Order, bool>>>(),
                It.IsAny<Expression<Func<Order, string>>>()))
            .ReturnsAsync((string?)null)
            .ReturnsAsync("INV-0000888");

        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Violation of UNIQUE KEY constraint UQ_Orders_IdempotencyKey"));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("INV-0000888");
        result.WasAlreadyInRequestedState.Should().BeTrue();
        result.Message.Should().Contain("مسبقاً");

        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    #endregion

    #region Helpers & Builders (دوال مساعدة لتجهيز الـ Mocks والكيانات)

    private void SetupExistingOrderReceipt(string? receiptNumber)
    {
        _orderRepoMock
            .Setup(r => r.GetAsync(
                It.IsAny<Expression<Func<Order, bool>>>(),
                It.IsAny<Expression<Func<Order, string>>>()))
            .ReturnsAsync(receiptNumber);
    }

    // محاكاة GetAsync مع Anonymous Type لجدول الورديات (Period + Register)
    private void SetupPeriods(params Period[] periods)
    {
        _periodRepoMock
            .Setup(r => r.GetAsync(
                It.IsAny<Expression<Func<Period, bool>>>(),
                It.IsAny<Expression<Func<Period, It.IsAnyType>>>()))
            .Returns(new InvocationFunc(invocation => InvokeProjectedGetAsync(invocation, periods)));
    }

    // محاكاة GetAsync مع Anonymous Type لجدول العملاء (Customer)
    private void SetupCustomers(params Customer[] customers)
    {
        _customerRepoMock
            .Setup(r => r.GetAsync(
                It.IsAny<Expression<Func<Customer, bool>>>(),
                It.IsAny<Expression<Func<Customer, It.IsAnyType>>>()))
            .Returns(new InvocationFunc(invocation => InvokeProjectedGetAsync(invocation, customers)));
    }

    // دالة عامة لإعادة استخدام محاكاة GetAsync<AnonymousType> لأي كيان بدون تكرار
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

    private void SetupEnrichedItems(List<EnrichedItemDto> items) =>
        _orderQueriesMock
            .Setup(q => q.GetEnrichedItemsAsync(It.IsAny<IEnumerable<CreateOrderDetailCommand>>()))
            .ReturnsAsync(items);

    private void SetupExchangeRates(Dictionary<int, decimal> rates) =>
        _exchangeRateCacheMock.Setup(c => c.GetActiveRatesAsync()).ReturnsAsync(rates);

    private void SetupSequenceNumber(string receiptNumber) =>
        _sequenceGeneratorMock
            .Setup(s => s.GetNextReceiptNumberAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(receiptNumber);

    private void SetupPromotionSuccess(List<EnrichedItemDto> promotedItems) =>
        _promotionServiceMock
            .Setup(p => p.ApplyPromotionsAsync(It.IsAny<List<EnrichedItemDto>>(), It.IsAny<Dictionary<int, decimal>>()))
            .ReturnsAsync(Result<List<EnrichedItemDto>>.Success(promotedItems));

    private void SetupPricingSuccess(OrderCalculationResult calcResult) =>
        _pricingServiceMock
            .Setup(p => p.CalculateTotalsAsync(It.IsAny<List<EnrichedItemDto>>(), It.IsAny<Dictionary<int, decimal>>()))
            .ReturnsAsync(Result<OrderCalculationResult>.Success(calcResult));

    private void SetupPaymentSuccess(int paymentStatusId) =>
        _paymentServiceMock
            .Setup(p => p.ProcessPaymentsAsync(
                It.IsAny<int>(), It.IsAny<decimal>(), It.IsAny<IReadOnlyList<CreateOrderPaymentCommand>?>(),
                It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int?>(), It.IsAny<string>(), It.IsAny<Dictionary<int, decimal>>()))
            .ReturnsAsync(Result<PaymentProcessingResult>.Success(
                new PaymentProcessingResult(paymentStatusId, 1150m, 0m, 0m)));

    private void SetupInventorySuccess() =>
        _inventoryServiceMock
            .Setup(i => i.DeductStockForSaleAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<List<ProcessedOrderItem>>()))
            .ReturnsAsync(Result<bool>.Success(true));

    private static Period CreateOpenPeriod(
        int periodId, int openedByUserId, int locationId, bool isClosed = false, bool isActive = true) =>
        new()
        {
            PeriodId = periodId,
            OpenedByUserId = openedByUserId,
            IsClosed = isClosed,
            IsActive = isActive,
            Register = new Register { LocationId = locationId }
        };

    private static EnrichedItemDto CreateEnrichedItem(int unitId, decimal qty, int currencyId = CurrencyConsts.YER) =>
        new(
            UnitId: unitId,
            Quantity: qty,
            ProductID: 10,
            CategoryID: 1,
            SalePrice: 500m,
            PiecesPerUnit: 1m,
            IsReturnable: true,
            CurrencyID: currencyId,
            TaxClassID: 2,
            TaxCalculationType: TaxCalculationTypes.Percentage,
            CurrentCost: 350m);

    private static OrderCalculationResult CreateOrderCalculationResult() =>
        new(
            TotalAmountYER: 1150m,
            TotalTaxAmountYER: 150m,
            TotalDiscountAmountYER: 0m,
            TotalCostYER: 700m,
            ProcessedItems: new List<ProcessedOrderItem>
            {
                new(
                    UnitId: 1, ProductId: 10, PiecesPerUnit: 1m, Quantity: 2m,
                    UnitPrice: 500m, UnitCost: 350m, CurrencyId: CurrencyConsts.YER, ExchangeRate: 1m,
                    DiscountAmount: 0m, TaxClassId: 2, IsFreeItem: false, IsReturnable: true,
                    PromoId: null, TaxTypeSnapshot: TaxCalculationTypes.Percentage,
                    TaxValueSnapshot: 15m, TaxAmountYER: 150m, SubTotalBaseYER: 1150m, ProfitAmountYER: 300m)
            });

    private static CreateOrderCommand CreateValidCommand() =>
        new(
            IdempotencyKey: Guid.NewGuid(),
            PeriodId: DefaultPeriodId,
            CustomerId: 10,
            Notes: "فاتورة بيع",
            Details: new List<CreateOrderDetailCommand> { new(UnitId: 1, Quantity: 2m) },
            Payments: new List<CreateOrderPaymentCommand>
            {
                new(PaymentMethodConsts.Cash, SystemAccountConsts.MainCashAccountId, CurrencyConsts.YER, 1150m, null, null)
            });

    #endregion
}