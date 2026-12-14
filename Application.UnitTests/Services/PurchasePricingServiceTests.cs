using System.Collections;
using System.Linq.Expressions;
using Application.Features.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using Application.Interfaces.Persistence;
using Application.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Services;

public class PurchasePricingServiceTests
{
    private readonly Mock<IGenericRepository<ProductUnit>> _unitRepoMock;
    private readonly PurchasePricingService _sut;

    public PurchasePricingServiceTests()
    {
        _unitRepoMock = new Mock<IGenericRepository<ProductUnit>>();

        // التجهيز الافتراضي لوحدة صالحة ومفعلة (كرتون = 6 حبات)
        SetupUnits(CreateUnit(unitId: 1, productId: 10, unitName: "كرتون", piecesPerUnit: 6m, isActive: true, isProductActive: true));

        _sut = new PurchasePricingService(_unitRepoMock.Object);
    }

    #region 1. فحوصات الرفض والحماية

    // يفحص رفض الحساب برمز 400 إذا كانت قائمة أصناف الفاتورة فارغة أو null
    [Fact]
    public async Task CalculateTotalsAsync_WhenItemsIsNullOrEmpty_ShouldReturn400Failure()
    {
        // Act
        var nullResult = await _sut.CalculateTotalsAsync(null!, null, 1m);
        var emptyResult = await _sut.CalculateTotalsAsync(new List<CreatePurchaseInvoiceItemDto>(), null, 1m);

        // Assert
        nullResult.IsSuccess.Should().BeFalse();
        nullResult.StatusCode.Should().Be(400);
        emptyResult.IsSuccess.Should().BeFalse();
        emptyResult.StatusCode.Should().Be(400);
    }

    // يفحص رفض الحساب برمز 400 إذا كان سعر الصرف صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-140)]
    public async Task CalculateTotalsAsync_WhenExchangeRateIsInvalid_ShouldReturn400Failure(decimal exchangeRate)
    {
        // Arrange
        var items = new[] { CreateItem() };

        // Act
        var result = await _sut.CalculateTotalsAsync(items, null, exchangeRate);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("سعر الصرف");
    }

    // يفحص إرجاع 404 إذا كانت إحدى الوحدات المطلوبة غير موجودة في قاعدة البيانات
    [Fact]
    public async Task CalculateTotalsAsync_WhenAnyRequestedUnitDoesNotExist_ShouldReturn404Failure()
    {
        // Arrange: الوحدة 99 غير موجودة
        var items = new[]
        {
            CreateItem(unitId: 1),
            CreateItem(unitId: 99)
        };

        // Act
        var result = await _sut.CalculateTotalsAsync(items, null, 1m);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }

    // يفحص رفض الشراء برمز 400 إذا كانت الوحدة معطلة أو المنتج الأب معطلاً
    [Theory]
    [InlineData(false, true)] // الوحدة معطلة
    [InlineData(true, false)] // المنتج الأب معطل
    public async Task CalculateTotalsAsync_WhenUnitOrParentProductIsInactive_ShouldReturn400Failure(
        bool isUnitActive, bool isProductActive)
    {
        // Arrange
        SetupUnits(CreateUnit(unitId: 1, productId: 10, isActive: isUnitActive, isProductActive: isProductActive));

        // Act
        var result = await _sut.CalculateTotalsAsync(new[] { CreateItem() }, null, 1m);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("معطّل حالياً");
    }

    // يفحص رفض الحساب برمز 400 إذا كان معامل التحويل PiecesPerUnit للوحدة صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public async Task CalculateTotalsAsync_WhenPiecesPerUnitIsInvalid_ShouldReturn400Failure(decimal piecesPerUnit)
    {
        // Arrange
        SetupUnits(CreateUnit(unitId: 1, productId: 10, piecesPerUnit: piecesPerUnit));

        // Act
        var result = await _sut.CalculateTotalsAsync(new[] { CreateItem() }, null, 1m);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("معامل التحويل");
    }

    // يفحص رفض السطر إذا كانت الكمية أو البونص أو السعر أو نسبة الضريبة خارج النطاق الصالح
    [Theory]
    [InlineData(0, 0, 500, 0)]     // كمية صفر
    [InlineData(5, -1, 500, 0)]    // بونص سالب
    [InlineData(5, 0, -100, 0)]    // سعر سالب
    [InlineData(5, 0, 500, -5)]    // ضريبة سالبة
    [InlineData(5, 0, 500, 105)]   // ضريبة أكبر من 100%
    public async Task CalculateTotalsAsync_WhenItemNumbersAreOutOfRange_ShouldReturn400Failure(
        decimal qty, decimal bonus, decimal price, decimal taxPct)
    {
        // Arrange
        var items = new[] { CreateItem(quantity: qty, bonusQty: bonus, unitPrice: price, taxPct: taxPct) };

        // Act
        var result = await _sut.CalculateTotalsAsync(items, null, 1m);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
    }

    // يفحص رفض الخصم السالب أو الخصم الذي يتجاوز إجمالي قيمة السطر (حماية قيد SQL وصحة الإدخال)
    [Theory]
    [InlineData(-50, "لا يمكن أن تكون سالبة")]
    [InlineData(6000, "تتجاوز إجمالي السطر")] // 5 × 1000 = 5000، الخصم 6000
    public async Task CalculateTotalsAsync_WhenDiscountIsNegativeOrExceedsLineGross_ShouldReturn400Failure(
        decimal discount, string expectedError)
    {
        // Arrange
        var items = new[] { CreateItem(quantity: 5m, unitPrice: 1_000m, discount: discount) };

        // Act
        var result = await _sut.CalculateTotalsAsync(items, null, 1m);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain(expectedError);
    }

    // يفحص رفض الفاتورة برمز 400 إذا تجاوز مجموع الدفعات الفورية إجمالي قيمة الفاتورة
    [Fact]
    public async Task CalculateTotalsAsync_WhenImmediatePaymentsExceedInvoiceTotal_ShouldReturn400Failure()
    {
        // Arrange: إجمالي الفاتورة = 5,000، والدفعة الفورية = 6,000
        var items = new[] { CreateItem(quantity: 5m, unitPrice: 1_000m) };
        var payments = new[] { new CreatePurchasePaymentItemDto(PaymentMethodConsts.Cash, 3, 6_000m) };

        // Act
        var result = await _sut.CalculateTotalsAsync(items, payments, 1m);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("يتجاوز إجمالي الفاتورة");
    }

    #endregion

    #region 2. الحسابات المحاسبية، العملة الأجنبية، تكرار الوحدة بتاريخ صلاحية مختلف، وحالة السداد

    // يفحص دقة حساب فاتورة مشتريات باليمني مع خصم وضريبة وبونص: التأكد من إجمالي الحبات والتكلفة الفعلية للوحدة بعد البونص (IAS 2)
    [Fact]
    public async Task CalculateTotalsAsync_WhenYemeniInvoiceWithDiscountTaxAndBonus_ShouldCalculateExactTotalsAndEffectiveCost()
    {
        // Arrange:
        // الكمية 10 + بونص 2 = 12 وحدة × 6 حبات = 72 حبة أساسية
        // الإجمالي قبل الخصم = 10 × 1,000 = 10,000 -> بعد الخصم (1,000) = 9,000
        // ضريبة 15% على 9,000 = 1,350 -> صافي السطر = 10,350
        // التكلفة الفعلية للوحدة = 10,350 / 12 = 862.5
        var expiry = new DateOnly(2027, 12, 31);
        var items = new[]
        {
            CreateItem(unitId: 1, quantity: 10m, bonusQty: 2m, unitPrice: 1_000m, discount: 1_000m, taxPct: 15m, expiry: expiry)
        };

        // Act
        var result = await _sut.CalculateTotalsAsync(items, payments: null, exchangeRate: 1m);

        // Assert: المجاميع الكلية
        result.IsSuccess.Should().BeTrue();
        result.Data!.TotalDiscountOriginal.Should().Be(1_000m);
        result.Data.TotalTaxOriginal.Should().Be(1_350m);
        result.Data.TotalAmountOriginal.Should().Be(10_350m);
        result.Data.PaymentStatusId.Should().Be(PaymentStatusConsts.Credit);

        // Assert: تفاصيل السطر
        result.Data.ProcessedItems.Should().ContainSingle();
        var line = result.Data.ProcessedItems[0];
        line.ProductId.Should().Be(10);
        line.PiecesPerUnitSnapshot.Should().Be(6m);
        line.TotalBasePieces.Should().Be(72m);
        line.TaxAmountOriginal.Should().Be(1_350m);
        line.SubTotalOriginal.Should().Be(10_350m);
        line.TaxAmountYER.Should().Be(1_350m);
        line.SubTotalBaseYER.Should().Be(10_350m);
        line.EffectiveUnitCostYER.Should().Be(862.5m);
        line.ExpiryDate.Should().Be(expiry);
    }

    // يفحص فاتورة مشتريات بعملة أجنبية (سعودي بسعر صرف 140): بقاء مجاميع الرأس بالعملة الأصلية وتحويل مبالغ السطر والتكلفة الفعلية إلى اليمني
    [Fact]
    public async Task CalculateTotalsAsync_WhenForeignCurrencyInvoice_ShouldKeepHeaderInOriginalAndConvertLineToYER()
    {
        // Arrange:
        // 5 × 20 سعودي = 100 سعودي، خصم 10 -> صافي قبل الضريبة 90 سعودي
        // ضريبة 10% = 9 سعودي -> صافي السطر = 99 سعودي
        // باليمني (× 140): الضريبة = 1,260، الصافي = 13,860، التكلفة الفعلية للوحدة = 13,860 / 5 = 2,772
        var items = new[]
        {
            CreateItem(unitId: 1, quantity: 5m, bonusQty: 0m, unitPrice: 20m, discount: 10m, taxPct: 10m)
        };

        // Act
        var result = await _sut.CalculateTotalsAsync(items, payments: null, exchangeRate: 140m);

        // Assert: الرأس بالعملة الأصلية (سعودي)
        result.IsSuccess.Should().BeTrue();
        result.Data!.TotalDiscountOriginal.Should().Be(10m);
        result.Data.TotalTaxOriginal.Should().Be(9m);
        result.Data.TotalAmountOriginal.Should().Be(99m);

        // Assert: التحويل لليمني في السطر
        var line = result.Data.ProcessedItems[0];
        line.TaxAmountYER.Should().Be(1_260m);
        line.SubTotalBaseYER.Should().Be(13_860m);
        line.EffectiveUnitCostYER.Should().Be(2_772m);
    }

    // يفحص السماح بتكرار نفس رقم الوحدة (UnitId) في سطرين بتاريخي صلاحية مختلفين دون خطأ في مطابقة عدد الوحدات
    [Fact]
    public async Task CalculateTotalsAsync_WhenSameUnitAppearsTwiceWithDifferentExpiryDates_ShouldProcessBothLines()
    {
        // Arrange
        var items = new[]
        {
            CreateItem(unitId: 1, quantity: 2m, unitPrice: 500m, expiry: new DateOnly(2027, 1, 1)),
            CreateItem(unitId: 1, quantity: 3m, unitPrice: 500m, expiry: new DateOnly(2027, 6, 1))
        };

        // Act
        var result = await _sut.CalculateTotalsAsync(items, payments: null, exchangeRate: 1m);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data!.ProcessedItems.Should().HaveCount(2);
        result.Data.TotalAmountOriginal.Should().Be(2_500m);
    }

    // يفحص تحديد حالة السداد (Credit / Partial / Paid) بدقة بناءً على نسبة الدفعات الفورية لإجمالي الفاتورة (بما فيها الفاتورة المجانية 0)
    [Theory]
    [InlineData(1000, 0, 0, PaymentStatusConsts.Credit)]     // بدون دفع -> آجل
    [InlineData(1000, 0, 400, PaymentStatusConsts.Partial)]  // دفع جزئي -> جزئي
    [InlineData(1000, 0, 1000, PaymentStatusConsts.Paid)]    // دفع كامل -> مدفوعة
    [InlineData(1000, 1000, 0, PaymentStatusConsts.Paid)]    // فاتورة مجانية (خصم 100% -> الإجمالي 0) -> مدفوعة
    public async Task CalculateTotalsAsync_ShouldDeterminePaymentStatusAccurately(
        decimal unitPrice, decimal discount, decimal paidNow, int expectedStatusId)
    {
        // Arrange
        var items = new[] { CreateItem(quantity: 1m, unitPrice: unitPrice, discount: discount) };
        var payments = paidNow > 0m
            ? new[] { new CreatePurchasePaymentItemDto(PaymentMethodConsts.Cash, 3, paidNow) }
            : null;

        // Act
        var result = await _sut.CalculateTotalsAsync(items, payments, exchangeRate: 1m);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data!.PaymentStatusId.Should().Be(expectedStatusId);
    }

    #endregion

    #region Helpers & Builders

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

    private static ProductUnit CreateUnit(
        int unitId = 1,
        int productId = 10,
        string unitName = "كرتون",
        decimal piecesPerUnit = 6m,
        bool isActive = true,
        bool isProductActive = true) =>
        new()
        {
            UnitId = unitId,
            ProductId = productId,
            UnitName = unitName,
            PiecesPerUnit = piecesPerUnit,
            IsActive = isActive,
            Product = new Product { Name = "حليب مجفف", IsActive = isProductActive }
        };

    private static CreatePurchaseInvoiceItemDto CreateItem(
        int unitId = 1,
        decimal quantity = 1m,
        decimal bonusQty = 0m,
        decimal unitPrice = 500m,
        decimal discount = 0m,
        decimal taxPct = 0m,
        DateOnly? expiry = null) =>
        new(
            UnitId: unitId,
            Quantity: quantity,
            BonusQuantity: bonusQty,
            UnitPrice: unitPrice,
            DiscountAmount: discount,
            TaxPercentage: taxPct,
            ExpiryDate: expiry);

    #endregion
}