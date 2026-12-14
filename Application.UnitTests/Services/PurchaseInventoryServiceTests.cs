using System.Collections;
using System.Linq.Expressions;
using Application.DTOs.PurchaseInvoices;
using Application.Interfaces.Persistence;
using Application.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Services;

public class PurchaseInventoryServiceTests
{
    private readonly Mock<IGenericRepository<InventoryBalance>> _inventoryBalanceRepoMock;
    private readonly Mock<IGenericRepository<InventoryLog>> _inventoryLogRepoMock;
    private readonly Mock<IGenericRepository<ProductUnit>> _unitRepoMock;
    private readonly Mock<IGenericRepository<ProductPriceHistory>> _priceHistoryRepoMock;

    private readonly PurchaseInventoryService _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 25, 14, 0, 0);
    private const int DefaultLocationId = 1;
    private const int DefaultUserId = 7;

    public PurchaseInventoryServiceTests()
    {
        _inventoryBalanceRepoMock = new Mock<IGenericRepository<InventoryBalance>>();
        _inventoryLogRepoMock = new Mock<IGenericRepository<InventoryLog>>();
        _unitRepoMock = new Mock<IGenericRepository<ProductUnit>>();
        _priceHistoryRepoMock = new Mock<IGenericRepository<ProductPriceHistory>>();

        // التجهيز الافتراضي الفارغ لكل المستودعات
        SetupAllActiveBalances();
        SetupLocationBalances();
        SetupProductUnits(new ProductUnit { UnitId = 1, ProductId = 10, PiecesPerUnit = 1m, SalePrice = 800m, IsActive = true });
        SetupCurrentPriceHistories();

        _sut = new PurchaseInventoryService(
            _inventoryBalanceRepoMock.Object,
            _inventoryLogRepoMock.Object,
            _unitRepoMock.Object,
            _priceHistoryRepoMock.Object);
    }

    #region 1. الحمايات الأولية وتفاصيل الفاتورة وتوريد المخزون

    // يفحص رمي ArgumentNullException إذا تم تمرير فاتورة مشتريات فارغة (null)
    [Fact]
    public async Task ApplyInventoryAndCostingAsync_WhenInvoiceIsNull_ShouldThrowArgumentNullException()
    {
        // Act
        var act = () => _sut.ApplyInventoryAndCostingAsync(
            null!, new List<ProcessedPurchaseItem> { CreateItem() }, DefaultLocationId, DefaultUserId, _fixedNow);

        // Assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    // يفحص التوقف فوراً دون استدعاء أي مستودع عندما تكون قائمة الأصناف المعالجة فارغة أو null
    [Fact]
    public async Task ApplyInventoryAndCostingAsync_WhenProcessedItemsIsEmpty_ShouldReturnWithoutTouchingRepositories()
    {
        // Arrange
        var invoice = new PurchaseInvoice();

        // Act
        await _sut.ApplyInventoryAndCostingAsync(invoice, new List<ProcessedPurchaseItem>(), DefaultLocationId, DefaultUserId, _fixedNow);

        // Assert
        invoice.PurchaseInvoiceDetails.Should().BeEmpty();
        _inventoryBalanceRepoMock.Verify(
            r => r.GetListTrackedAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>()),
            Times.Never);
        _inventoryLogRepoMock.Verify(r => r.AddAsync(It.IsAny<InventoryLog>()), Times.Never);
        _priceHistoryRepoMock.Verify(r => r.AddAsync(It.IsAny<ProductPriceHistory>()), Times.Never);
    }

    // يفحص إضافة سطر PurchaseInvoiceDetail بكامل بياناته ولقطاته وتحديث رصيد موجود وتوثيق InventoryLog موجب بسبب Purchase
    [Fact]
    public async Task ApplyInventoryAndCostingAsync_WhenExistingBalance_ShouldAddDetailUpdateBalanceAndLogPurchase()
    {
        // Arrange
        var invoice = new PurchaseInvoice();
        var locBalance = new InventoryBalance { LocationId = DefaultLocationId, ProductId = 10, Quantity = 10m };
        SetupLocationBalances(locBalance);
        var addedLogs = CaptureAddedLogs();

        var expiry = new DateOnly(2027, 6, 30);
        var item = CreateItem(
            unitId: 2, productId: 10, piecesPerUnit: 6m, quantity: 2m, bonusQty: 1m,
            totalBasePieces: 18m, subTotalBaseYer: 9_000m, expiryDate: expiry);

        // Act
        await _sut.ApplyInventoryAndCostingAsync(invoice, new[] { item }, DefaultLocationId, DefaultUserId, _fixedNow);

        // Assert: تفاصيل الفاتورة
        invoice.PurchaseInvoiceDetails.Should().ContainSingle();
        var detail = invoice.PurchaseInvoiceDetails.First();
        detail.UnitId.Should().Be(2);
        detail.PiecesPerUnitSnapshot.Should().Be(6m);
        detail.Quantity.Should().Be(2m);
        detail.BonusQuantity.Should().Be(1m);
        detail.ExpiryDate.Should().Be(expiry);
        detail.SubTotalBaseYer.Should().Be(9_000m);
        detail.IsActive.Should().BeTrue();
        detail.CreatedBy.Should().Be(DefaultUserId);

        // Assert: تحديث رصيد المخزون في موقع الاستلام
        locBalance.Quantity.Should().Be(28m); // 10 + 18
        locBalance.LastModified.Should().Be(_fixedNow);
        locBalance.UserModified.Should().Be(DefaultUserId);

        // Assert: سجل حركة الدخول
        addedLogs.Should().ContainSingle();
        addedLogs[0].UnitId.Should().Be(2);
        addedLogs[0].PurchaseInvoice.Should().BeSameAs(invoice);
        addedLogs[0].LocationId.Should().Be(DefaultLocationId);
        addedLogs[0].ChangeQuantity.Should().Be(18m);
        addedLogs[0].BalanceAfterChange.Should().Be(28m);
        addedLogs[0].ReasonTypeId.Should().Be(InventoryReasonConsts.Purchase);
        addedLogs[0].LogDate.Should().Be(_fixedNow);
    }

    // يفحص إنشاء سجل InventoryBalance جديد مقرب لـ 3 خانات عشرية عند عدم وجود رصيد مسبق للمنتج في موقع الاستلام
    [Fact]
    public async Task ApplyInventoryAndCostingAsync_WhenNoBalanceInReceivingLocation_ShouldCreateNewRoundedBalance()
    {
        // Arrange
        var invoice = new PurchaseInvoice();
        var addedBalances = CaptureAddedBalances();
        var item = CreateItem(productId: 10, totalBasePieces: 12.3456m, subTotalBaseYer: 5_000m);

        // Act
        await _sut.ApplyInventoryAndCostingAsync(invoice, new[] { item }, DefaultLocationId, DefaultUserId, _fixedNow);

        // Assert
        addedBalances.Should().ContainSingle();
        addedBalances[0].LocationId.Should().Be(DefaultLocationId);
        addedBalances[0].ProductId.Should().Be(10);
        addedBalances[0].Quantity.Should().Be(12.346m); // مقرب لـ 3 منازل عشرية
        addedBalances[0].CreatedBy.Should().Be(DefaultUserId);
    }

    // يفحص تكرار نفس المنتج في سطرين بالفاتورة (كرتون + حبات): زيادة متتابعة للرصيد وسجلين للمخزون وتجميع الكمية والتكلفة في سجل تكلفة واحد
    [Fact]
    public async Task ApplyInventoryAndCostingAsync_WhenSameProductAppearsInTwoLines_ShouldUpdateRunningBalanceAndCombineWac()
    {
        // Arrange:
        // الرصيد الابتدائي 5. السطر1 يضيف 12 بتكلفة 6,000، السطر2 يضيف 8 بتكلفة 4,400
        // الرصيد المتتابع: 17 ثم 25. المتوسط المجمع: (6,000 + 4,400) / (12 + 8) = 520
        var invoice = new PurchaseInvoice();
        var locBalance = new InventoryBalance { LocationId = DefaultLocationId, ProductId = 10, Quantity = 5m };
        SetupLocationBalances(locBalance);

        var addedLogs = CaptureAddedLogs();
        var addedHistories = CaptureAddedPriceHistories();

        var items = new[]
        {
            CreateItem(unitId: 2, productId: 10, piecesPerUnit: 12m, quantity: 1m, totalBasePieces: 12m, subTotalBaseYer: 6_000m),
            CreateItem(unitId: 1, productId: 10, piecesPerUnit: 1m, quantity: 8m, totalBasePieces: 8m, subTotalBaseYer: 4_400m)
        };

        // Act
        await _sut.ApplyInventoryAndCostingAsync(invoice, items, DefaultLocationId, DefaultUserId, _fixedNow);

        // Assert: المخزون وسجلاته المتتابعة
        locBalance.Quantity.Should().Be(25m);
        addedLogs.Should().HaveCount(2);
        addedLogs[0].BalanceAfterChange.Should().Be(17m);
        addedLogs[1].BalanceAfterChange.Should().Be(25m);

        // Assert: سجل تكلفة واحد مجمّع للمنتج 10 بقيمة 520
        addedHistories.Should().ContainSingle();
        addedHistories[0].EffectiveCost.Should().Be(520m);
    }

    #endregion

    #region 2. حساب المتوسط المرجّح (IAS 2 WAC) وتحديث ProductPriceHistory

    // يفحص حساب المتوسط المرجّح عبر جميع المواقع النشطة فقط (مع تجاهل المواقع المعطّلة) وإغلاق السجل القديم مع الحفاظ على سعر البيع الحالي
    [Fact]
    public async Task ApplyInventoryAndCostingAsync_WhenOldStockAcrossActiveAndInactiveLocations_ShouldCalculateWacIgnoringInactiveAndPreserveSalePrice()
    {
        // Arrange:
        // فرع 1 نشط = 40، فرع 2 نشط = 60 -> إجمالي القديم = 100. فرع 3 معطل = 500 (يجب تجاهله!)
        // التكلفة القديمة = 500، سعر البيع المحفوظ في التاريخ = 850 (مختلف عن baseUnit.SalePrice = 800 للتأكد من حفظه)
        // شحنة جديدة = 100 حبة بتكلفة 70,000 -> المتوسط = ((100 × 500) + 70,000) / 200 = 600
        SetupAllActiveBalances(
            new InventoryBalance { ProductId = 10, Quantity = 40m, Location = new Location { IsActive = true } },
            new InventoryBalance { ProductId = 10, Quantity = 60m, Location = new Location { IsActive = true } },
            new InventoryBalance { ProductId = 10, Quantity = 500m, Location = new Location { IsActive = false } });

        var oldHistory = new ProductPriceHistory
        {
            UnitId = 1,
            EffectiveCost = 500m,
            EffectivePrice = 850m,
            ChangeDate = _fixedNow.AddDays(-10),
            EndDate = null,
            IsCurrent = true,
            IsActive = true
        };
        SetupCurrentPriceHistories(oldHistory);
        var addedHistories = CaptureAddedPriceHistories();

        var item = CreateItem(productId: 10, totalBasePieces: 100m, subTotalBaseYer: 70_000m);

        // Act
        await _sut.ApplyInventoryAndCostingAsync(new PurchaseInvoice(), new[] { item }, DefaultLocationId, DefaultUserId, _fixedNow);

        // Assert: إغلاق السجل القديم
        oldHistory.IsCurrent.Should().BeFalse();
        oldHistory.EndDate.Should().Be(_fixedNow);
        oldHistory.LastModified.Should().Be(_fixedNow);
        oldHistory.UserModified.Should().Be(DefaultUserId);

        // Assert: السجل الجديد بالتكلفة المرجحة 600 والحفاظ على سعر البيع 850
        addedHistories.Should().ContainSingle();
        var newHist = addedHistories[0];
        newHist.UnitId.Should().Be(1);
        newHist.EffectiveCost.Should().Be(600m);
        newHist.EffectivePrice.Should().Be(850m); // لم يتغير سعر البيع
        newHist.ChangeDate.Should().Be(_fixedNow);
        newHist.EndDate.Should().BeNull();
        newHist.IsCurrent.Should().BeTrue();
        newHist.IsActive.Should().BeTrue();
    }

    // يفحص تأثير كمية البونص المجانية في تخفيض متوسط التكلفة المرجح وفق معيار IAS 2 وتقريبها لـ 4 منازل عشرية
    [Fact]
    public async Task ApplyInventoryAndCostingAsync_WhenPurchaseIncludesFreeBonus_ShouldDiluteWeightedAverageCost()
    {
        // Arrange:
        // قديم: 100 حبة × 500 = 50,000
        // جديد: 100 مشتراة + 25 بونص = 125 حبة بتكلفة إجمالية 50,000
        // المتوسط = (50,000 + 50,000) / (100 + 125) = 100,000 / 225 = 444.4444
        SetupAllActiveBalances(new InventoryBalance { ProductId = 10, Quantity = 100m, Location = new Location { IsActive = true } });
        SetupCurrentPriceHistories(new ProductPriceHistory
        {
            UnitId = 1,
            EffectiveCost = 500m,
            EffectivePrice = 700m,
            ChangeDate = _fixedNow.AddDays(-5),
            IsCurrent = true,
            IsActive = true
        });
        var addedHistories = CaptureAddedPriceHistories();

        var item = CreateItem(productId: 10, quantity: 100m, bonusQty: 25m, totalBasePieces: 125m, subTotalBaseYer: 50_000m);

        // Act
        await _sut.ApplyInventoryAndCostingAsync(new PurchaseInvoice(), new[] { item }, DefaultLocationId, DefaultUserId, _fixedNow);

        // Assert
        addedHistories.Should().ContainSingle();
        addedHistories[0].EffectiveCost.Should().Be(444.4444m);
    }

    // يفحص شراء منتج لأول مرة (بدون رصيد قديم ولا سجل تكلفة سابق): يحسب التكلفة من الشحنة فقط ويأخذ سعر البيع من الوحدة الأساسية
    [Fact]
    public async Task ApplyInventoryAndCostingAsync_WhenFirstTimePurchaseWithNoHistory_ShouldCreateHistoryUsingBaseUnitSalePrice()
    {
        // Arrange: لا رصيد قديم ولا سجل تكلفة، baseUnit.SalePrice = 950
        SetupProductUnits(new ProductUnit { UnitId = 1, ProductId = 10, PiecesPerUnit = 1m, SalePrice = 950m, IsActive = true });
        var addedHistories = CaptureAddedPriceHistories();

        var item = CreateItem(productId: 10, totalBasePieces: 20m, subTotalBaseYer: 11_000m); // 550 للحبة

        // Act
        await _sut.ApplyInventoryAndCostingAsync(new PurchaseInvoice(), new[] { item }, DefaultLocationId, DefaultUserId, _fixedNow);

        // Assert
        addedHistories.Should().ContainSingle();
        addedHistories[0].EffectiveCost.Should().Be(550m);
        addedHistories[0].EffectivePrice.Should().Be(950m);
        addedHistories[0].IsCurrent.Should().BeTrue();
    }

    // يفحص عدم إغلاق السجل الحالي وعدم إنشاء سجل ProductPriceHistory جديد عندما تتطابق التكلفة الجديدة مع القديمة تماماً
    [Fact]
    public async Task ApplyInventoryAndCostingAsync_WhenNewCostEqualsExistingCost_ShouldNotCreateNewPriceHistory()
    {
        // Arrange: القديم 100 × 500، الجديد 50 × 500 = 25,000 -> المتوسط يبقى 500 بالضبط
        SetupAllActiveBalances(new InventoryBalance { ProductId = 10, Quantity = 100m, Location = new Location { IsActive = true } });
        var currentHist = new ProductPriceHistory
        {
            UnitId = 1,
            EffectiveCost = 500m,
            EffectivePrice = 750m,
            ChangeDate = _fixedNow.AddDays(-3),
            IsCurrent = true,
            IsActive = true
        };
        SetupCurrentPriceHistories(currentHist);

        var item = CreateItem(productId: 10, totalBasePieces: 50m, subTotalBaseYer: 25_000m);

        // Act
        await _sut.ApplyInventoryAndCostingAsync(new PurchaseInvoice(), new[] { item }, DefaultLocationId, DefaultUserId, _fixedNow);

        // Assert
        currentHist.IsCurrent.Should().BeTrue();
        currentHist.EndDate.Should().BeNull();
        _priceHistoryRepoMock.Verify(r => r.AddAsync(It.IsAny<ProductPriceHistory>()), Times.Never);
    }

    // يفحص منع التداخل الزمني عندما يكون وقت العملية أقدم من تاريخ بداية السجل الحالي (now < currentHist.ChangeDate)
    [Fact]
    public async Task ApplyInventoryAndCostingAsync_WhenNowIsEarlierThanCurrentHistoryChangeDate_ShouldAlignEndAndStartDatesWithoutOverlap()
    {
        // Arrange: السجل الحالي يبدأ بعد ساعتين من _fixedNow
        var futureChangeDate = _fixedNow.AddHours(2);
        var currentHist = new ProductPriceHistory
        {
            UnitId = 1,
            EffectiveCost = 400m,
            EffectivePrice = 700m,
            ChangeDate = futureChangeDate,
            IsCurrent = true,
            IsActive = true
        };
        SetupCurrentPriceHistories(currentHist);
        var addedHistories = CaptureAddedPriceHistories();

        var item = CreateItem(productId: 10, totalBasePieces: 10m, subTotalBaseYer: 6_000m);

        // Act
        await _sut.ApplyInventoryAndCostingAsync(new PurchaseInvoice(), new[] { item }, DefaultLocationId, DefaultUserId, _fixedNow);

        // Assert: تاريخ انتهاء القديم يساوي تاريخ بداية الجديد (لا يوجد تداخل زمني)
        currentHist.EndDate.Should().Be(futureChangeDate);
        addedHistories.Should().ContainSingle();
        addedHistories[0].ChangeDate.Should().Be(futureChangeDate);
    }

    // يفحص تجاوز تحديث سجل التكلفة بأمان إذا لم يكن للمنتج وحدة أساسية مفعلة (PiecesPerUnit == 1) مع استمرار توريد المخزون
    [Fact]
    public async Task ApplyInventoryAndCostingAsync_WhenProductHasNoActiveBaseUnit_ShouldStillRestockAndSkipPriceHistory()
    {
        // Arrange: توجد وحدة كرتون فقط (PiecesPerUnit = 12) ولا توجد وحدة أساسية (PiecesPerUnit = 1)
        SetupProductUnits(new ProductUnit { UnitId = 2, ProductId = 10, PiecesPerUnit = 12m, SalePrice = 5000m, IsActive = true });
        var addedLogs = CaptureAddedLogs();

        var item = CreateItem(unitId: 2, productId: 10, piecesPerUnit: 12m, totalBasePieces: 12m, subTotalBaseYer: 4_000m);

        // Act
        await _sut.ApplyInventoryAndCostingAsync(new PurchaseInvoice(), new[] { item }, DefaultLocationId, DefaultUserId, _fixedNow);

        // Assert
        addedLogs.Should().ContainSingle();
        _priceHistoryRepoMock.Verify(r => r.AddAsync(It.IsAny<ProductPriceHistory>()), Times.Never);
    }

    #region 3. إعادة حساب المتوسط المرجّح (WAC) عند الإلغاء والمرتجع وإلغاء المرتجع

    // يفحص المعادلة العكسية عند إلغاء فاتورة شراء أو عمل مرتجع مشتريات: إرجاع المتوسط من 600 إلى 500 في ProductPriceHistory
    [Fact]
    public async Task AdjustCostOnReversalAsync_WhenReversingPurchaseOrCreatingReturn_ShouldRecalculateWacAndOpenNewHistory()
    {
        // Arrange: المخزون الحالي 20 حبة بمتوسط 600 (= 12,000). نعكس شراء 10 حبات بتكلفة 7,000 -> المتبقي 10 بقيمة 5,000 -> التكلفة 500
        SetupAllActiveBalances(new InventoryBalance { ProductId = 10, Quantity = 20m, Location = new Location { IsActive = true } });
        var currentHist = new ProductPriceHistory
        {
            UnitId = 1,
            EffectiveCost = 600m,
            EffectivePrice = 1_000m,
            ChangeDate = _fixedNow.AddHours(-1),
            IsCurrent = true,
            IsActive = true
        };
        SetupCurrentPriceHistories(currentHist);
        var addedHistories = CaptureAddedPriceHistories();

        var changes = new Dictionary<int, (decimal BasePieces, decimal ValueYER)>
        {
            [10] = (BasePieces: 10m, ValueYER: 7_000m)
        };

        // Act
        await _sut.AdjustCostOnReversalAsync(changes, isAddingBack: false, DefaultUserId, _fixedNow);

        // Assert
        currentHist.IsCurrent.Should().BeFalse();
        currentHist.EndDate.Should().Be(_fixedNow);

        addedHistories.Should().ContainSingle();
        addedHistories[0].EffectiveCost.Should().Be(500m);
        addedHistories[0].EffectivePrice.Should().Be(1_000m); // الحفاظ على سعر البيع
        addedHistories[0].IsCurrent.Should().BeTrue();
    }

    // يفحص المعادلة الموجبة عند إلغاء مرتجع مشتريات: إعادة المتوسط من 500 إلى 600 في ProductPriceHistory
    [Fact]
    public async Task AdjustCostOnReversalAsync_WhenCancellingPurchaseReturn_ShouldAddValueBackToWac()
    {
        // Arrange: المخزون الحالي 10 حبات بمتوسط 500 (= 5,000). نلغي مرتجع 10 حبات بقيمة 7,000 -> 12,000 / 20 = 600
        SetupAllActiveBalances(new InventoryBalance { ProductId = 10, Quantity = 10m, Location = new Location { IsActive = true } });
        var currentHist = new ProductPriceHistory
        {
            UnitId = 1,
            EffectiveCost = 500m,
            EffectivePrice = 1_000m,
            ChangeDate = _fixedNow.AddHours(-1),
            IsCurrent = true,
            IsActive = true
        };
        SetupCurrentPriceHistories(currentHist);
        var addedHistories = CaptureAddedPriceHistories();

        var changes = new Dictionary<int, (decimal BasePieces, decimal ValueYER)>
        {
            [10] = (BasePieces: 10m, ValueYER: 7_000m)
        };

        // Act
        await _sut.AdjustCostOnReversalAsync(changes, isAddingBack: true, DefaultUserId, _fixedNow);

        // Assert
        currentHist.IsCurrent.Should().BeFalse();
        addedHistories.Should().ContainSingle();
        addedHistories[0].EffectiveCost.Should().Be(600m);
        addedHistories[0].EffectivePrice.Should().Be(1_000m);
    }

    // يفحص الحماية عند تصفير المخزون بالكامل (remainingQty == 0) بعدم تغيير السجل إلى صفر أو القسمة على صفر
    [Fact]
    public async Task AdjustCostOnReversalAsync_WhenRemainingStockBecomesZero_ShouldKeepCurrentHistoryUntouched()
    {
        SetupAllActiveBalances(new InventoryBalance { ProductId = 10, Quantity = 10m, Location = new Location { IsActive = true } });
        var currentHist = new ProductPriceHistory { UnitId = 1, EffectiveCost = 500m, EffectivePrice = 1_000m, IsCurrent = true, IsActive = true };
        SetupCurrentPriceHistories(currentHist);

        var changes = new Dictionary<int, (decimal BasePieces, decimal ValueYER)>
        {
            [10] = (BasePieces: 10m, ValueYER: 5_000m)
        };

        await _sut.AdjustCostOnReversalAsync(changes, isAddingBack: false, DefaultUserId, _fixedNow);

        currentHist.IsCurrent.Should().BeTrue();
        _priceHistoryRepoMock.Verify(r => r.AddAsync(It.IsAny<ProductPriceHistory>()), Times.Never);
    }

    #endregion

    #endregion

    #region Helpers & Builders (دوال مساعدة لتجهيز الـ Mocks والبيانات)

    private void SetupAllActiveBalances(params InventoryBalance[] balances) =>
        SetupProjectedGetAll(_inventoryBalanceRepoMock, balances);

    private void SetupLocationBalances(params InventoryBalance[] balances) =>
        _inventoryBalanceRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>()))
            .ReturnsAsync((Expression<Func<InventoryBalance, bool>> pred) => balances.Where(pred.Compile()).ToList());

    private void SetupProductUnits(params ProductUnit[] units) =>
        SetupProjectedGetAll(_unitRepoMock, units);

    private void SetupCurrentPriceHistories(params ProductPriceHistory[] histories) =>
        _priceHistoryRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<ProductPriceHistory, bool>>>()))
            .ReturnsAsync((Expression<Func<ProductPriceHistory, bool>> pred) => histories.Where(pred.Compile()).ToList());

    private List<InventoryBalance> CaptureAddedBalances()
    {
        var list = new List<InventoryBalance>();
        _inventoryBalanceRepoMock
            .Setup(r => r.AddAsync(It.IsAny<InventoryBalance>()))
            .Callback<InventoryBalance>(b => list.Add(b))
            .ReturnsAsync((InventoryBalance b) => b);
        return list;
    }

    private List<InventoryLog> CaptureAddedLogs()
    {
        var list = new List<InventoryLog>();
        _inventoryLogRepoMock
            .Setup(r => r.AddAsync(It.IsAny<InventoryLog>()))
            .Callback<InventoryLog>(l => list.Add(l))
            .ReturnsAsync((InventoryLog l) => l);
        return list;
    }

    private List<ProductPriceHistory> CaptureAddedPriceHistories()
    {
        var list = new List<ProductPriceHistory>();
        _priceHistoryRepoMock
            .Setup(r => r.AddAsync(It.IsAny<ProductPriceHistory>()))
            .Callback<ProductPriceHistory>(p => list.Add(p))
            .ReturnsAsync((ProductPriceHistory p) => p);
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

    private static ProcessedPurchaseItem CreateItem(
        int unitId = 1,
        int productId = 10,
        decimal piecesPerUnit = 1m,
        decimal quantity = 10m,
        decimal bonusQty = 0m,
        decimal totalBasePieces = 10m,
        decimal subTotalBaseYer = 5_000m,
        DateOnly? expiryDate = null) =>
        new(
            UnitId: unitId,
            ProductId: productId,
            ProductName: "منتج مشتريات",
            PiecesPerUnitSnapshot: piecesPerUnit,
            Quantity: quantity,
            BonusQuantity: bonusQty,
            TotalBasePieces: totalBasePieces,
            UnitPrice: 500m,
            DiscountAmount: 0m,
            TaxPercentage: 0m,
            ExpiryDate: expiryDate,
            TaxAmountOriginal: 0m,
            SubTotalOriginal: subTotalBaseYer,
            TaxAmountYER: 0m,
            SubTotalBaseYER: subTotalBaseYer,
            EffectiveUnitCostYER: totalBasePieces > 0 ? Math.Round(subTotalBaseYer / totalBasePieces, 4) : 0m);

    #endregion
}