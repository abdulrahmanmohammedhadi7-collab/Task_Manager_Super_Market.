using Application.DTOs.Application.Features.Orders.DTOs;
using Application.Interfaces.Models;
using Application.Interfaces.Services;
using Application.Services;
using Domain.Constants;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Services
{
    public class PromotionServiceTests
    {
        private readonly Mock<IPromotionCacheService> _promoCacheMock;
        private readonly Mock<ICategoryCacheService> _categoryCacheMock;
        private readonly Mock<IDateTimeProvider> _dateTimeMock;
        private readonly PromotionService _sut;

        private readonly DateTime _fixedNow = new(2026, 3, 25, 12, 0, 0);

        public PromotionServiceTests()
        {
            _promoCacheMock = new Mock<IPromotionCacheService>();
            _categoryCacheMock = new Mock<ICategoryCacheService>();
            _dateTimeMock = new Mock<IDateTimeProvider>();

            _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);

            // التجهيز الافتراضي: كل قسم يرجع نفسه فقط كأجداد، ولا توجد عروض مفعلة
            _categoryCacheMock
                .Setup(c => c.GetAncestorsAndSelfAsync(It.IsAny<int>()))
                .ReturnsAsync((int catId) => new List<int> { catId });

            SetupPromoLookups();

            _sut = new PromotionService(
                _promoCacheMock.Object,
                _categoryCacheMock.Object,
                _dateTimeMock.Object);
        }

        #region 1. الحالات الأساسية، الصلاحية الزمنية، والحد الأدنى للكمية

        // يفحص بقاء الخصم صفراً و AppliedPromoID فارغاً عندما لا توجد عروض مطابقة للمنتج أو قسمه
        [Fact]
        public async Task ApplyPromotionsAsync_WhenNoPromosMatch_ShouldReturnItemsWithZeroDiscountAndNullPromoId()
        {
            // Arrange
            var items = new List<EnrichedItemDto> { CreateItem(productId: 10, categoryId: 1, quantity: 2m, salePrice: 500m) };

            // Act
            var result = await _sut.ApplyPromotionsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data.Should().ContainSingle();
            result.Data![0].PromoDiscountBaseYER.Should().Be(0m);
            result.Data[0].AppliedPromoID.Should().BeNull();
        }

        // يفحص استبعاد العروض المنتهية الصلاحية أو التي لم يبدأ تاريخها بعد وفق توقيت اليمن الحالي
        [Theory]
        [InlineData(-10, -1)] // عرض منتهي أمس
        [InlineData(1, 10)]   // عرض يبدأ غداً
        public async Task ApplyPromotionsAsync_WhenPromoIsExpiredOrNotStartedYet_ShouldIgnorePromo(
            int startDaysOffset, int endDaysOffset)
        {
            // Arrange
            var promo = CreatePromo(
                promoId: 1,
                type: PromoTypes.PercentDiscount,
                start: _fixedNow.AddDays(startDaysOffset),
                end: _fixedNow.AddDays(endDaysOffset),
                rules: new() { new(ThresholdValue: 1m, RewardValue: 20m) });

            SetupPromoLookups(productPromos: new[] { (10, promo) });
            var items = new List<EnrichedItemDto> { CreateItem(productId: 10, quantity: 2m, salePrice: 500m) };

            // Act
            var result = await _sut.ApplyPromotionsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data![0].PromoDiscountBaseYER.Should().Be(0m);
            result.Data[0].AppliedPromoID.Should().BeNull();
        }

        // يفحص قبول العرض عند الحدود الزمنية الدقيقة (تاريخ البداية أو النهاية يساوي اللحظة الحالية تماماً)
        [Theory]
        [InlineData(0, 5)]  // يبدأ الآن بالضبط
        [InlineData(-5, 0)] // ينتهي الآن بالضبط
        public async Task ApplyPromotionsAsync_WhenPromoIsOnExactStartOrEndBoundary_ShouldApplyPromo(
            int startDaysOffset, int endDaysOffset)
        {
            // Arrange
            var promo = CreatePromo(
                promoId: 2,
                type: PromoTypes.FixedDiscount,
                start: _fixedNow.AddDays(startDaysOffset),
                end: _fixedNow.AddDays(endDaysOffset),
                rules: new() { new(ThresholdValue: 1m, RewardValue: 100m) });

            SetupPromoLookups(productPromos: new[] { (10, promo) });
            var items = new List<EnrichedItemDto> { CreateItem(productId: 10, quantity: 1m, salePrice: 500m) };

            // Act
            var result = await _sut.ApplyPromotionsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data![0].AppliedPromoID.Should().Be(2);
            result.Data[0].PromoDiscountBaseYER.Should().Be(100m);
        }

        // يفحص عدم تطبيق العرض عندما تكون كمية الصنف أقل من الحد الأدنى المطلوب في قواعد العرض
        [Fact]
        public async Task ApplyPromotionsAsync_WhenQuantityIsBelowThreshold_ShouldNotApplyPromo()
        {
            // Arrange: العرض يتطلب شراء 5 حبات على الأقل، والعميل اشترى 4
            var promo = CreatePromo(
                promoId: 3,
                type: PromoTypes.PercentDiscount,
                rules: new() { new(ThresholdValue: 5m, RewardValue: 15m) });

            SetupPromoLookups(productPromos: new[] { (10, promo) });
            var items = new List<EnrichedItemDto> { CreateItem(productId: 10, quantity: 4m, salePrice: 500m) };

            // Act
            var result = await _sut.ApplyPromotionsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data![0].PromoDiscountBaseYER.Should().Be(0m);
            result.Data[0].AppliedPromoID.Should().BeNull();
        }

        #endregion

        #region 2. أنواع العروض الثلاثة (Percent, Fixed, BOGO) وحماية النسب والسقف

        // يفحص حساب خصم النسبة المئوية باليمني وبعملة أجنبية مع تطبيق سعر الصرف والتقريب لخانتين
        [Theory]
        [InlineData(CurrencyConsts.YER, 1, 2, 500, 15, 150)]    // يمني: 2 × 500 × 1 × 15% = 150
        [InlineData(2, 530, 2, 10, 10, 1060)]                   // أجنبي: 2 × 10 × 530 × 10% = 1060
        public async Task ApplyPromotionsAsync_WhenPercentDiscount_ShouldCalculateAccuratelyForLocalAndForeignCurrencies(
            int currencyId, decimal rate, decimal qty, decimal price, decimal percent, decimal expectedDiscount)
        {
            // Arrange
            var promo = CreatePromo(
                promoId: 10,
                type: PromoTypes.PercentDiscount,
                rules: new() { new(ThresholdValue: 1m, RewardValue: percent) });

            SetupPromoLookups(productPromos: new[] { (10, promo) });
            var rates = currencyId != CurrencyConsts.YER
                ? new Dictionary<int, decimal> { [currencyId] = rate }
                : new Dictionary<int, decimal>();

            var items = new List<EnrichedItemDto>
        {
            CreateItem(productId: 10, quantity: qty, salePrice: price, currencyId: currencyId)
        };

            // Act
            var result = await _sut.ApplyPromotionsAsync(items, rates);

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data![0].AppliedPromoID.Should().Be(10);
            result.Data[0].PromoDiscountBaseYER.Should().Be(expectedDiscount);
        }

        // يفحص رفض العملية وإرجاع خطأ إذا كانت قاعدة خصم النسبة المئوية أكبر من 100%
        [Fact]
        public async Task ApplyPromotionsAsync_WhenPercentDiscountExceeds100_ShouldReturnFailure()
        {
            // Arrange
            var invalidPromo = CreatePromo(
                promoId: 99,
                type: PromoTypes.PercentDiscount,
                rules: new() { new(ThresholdValue: 1m, RewardValue: 120m) });

            SetupPromoLookups(productPromos: new[] { (10, invalidPromo) });
            var items = new List<EnrichedItemDto> { CreateItem(productId: 10, quantity: 1m, salePrice: 500m) };

            // Act
            var result = await _sut.ApplyPromotionsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("99").And.Contain("أكبر من 100%");
        }

        // يفحص خصم المبلغ الثابت باليمني وتقييده بسقف القيمة الإجمالية للصنف حتى لا يتجاوز سعره
        [Theory]
        [InlineData(2, 500, 250, 250)]  // قيمة السطر 1000 والخصم 250 -> يأخذ 250
        [InlineData(1, 300, 500, 300)]  // قيمة السطر 300 والخصم 500 -> يُقيّد بسقف 300
        public async Task ApplyPromotionsAsync_WhenFixedDiscount_ShouldApplyAndCapAtTotalItemValue(
            decimal qty, decimal price, decimal rewardYER, decimal expectedDiscount)
        {
            // Arrange
            var promo = CreatePromo(
                promoId: 11,
                type: PromoTypes.FixedDiscount,
                rules: new() { new(ThresholdValue: 1m, RewardValue: rewardYER) });

            SetupPromoLookups(productPromos: new[] { (10, promo) });
            var items = new List<EnrichedItemDto> { CreateItem(productId: 10, quantity: qty, salePrice: price) };

            // Act
            var result = await _sut.ApplyPromotionsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data![0].AppliedPromoID.Should().Be(11);
            result.Data[0].PromoDiscountBaseYER.Should().Be(expectedDiscount);
        }

        // يفحص عرض (اشترِ 2 واحصل على 1 مجاناً - BOGO) لمختلف الكميات والتأكد من استبعاد الكمية غير المكتملة
        [Theory]
        [InlineData(2, 0, false)]    // غير مكتمل: Floor(2/3) = 0 -> يُستبعد
        [InlineData(3, 100, true)]   // مجموعة مكتملة -> خصم حبة واحدة (100)
        [InlineData(5, 100, true)]   // مجموعة مكتملة + 2 غير مكتملة -> خصم حبة واحدة (100)
        [InlineData(6, 200, true)]   // مجموعتان مكتملتان -> خصم حبتين (200)
        public async Task ApplyPromotionsAsync_WhenBogoBuy2Get1_ShouldDiscountOnlyCompletedBundles(
            decimal qty, decimal expectedDiscount, bool shouldApply)
        {
            // Arrange: اشترِ 2 (Threshold) واحصل على 1 مجاناً (Reward)، سعر الحبة 100
            var promo = CreatePromo(
                promoId: 12,
                type: PromoTypes.BOGO,
                rules: new() { new(ThresholdValue: 2m, RewardValue: 1m) });

            SetupPromoLookups(productPromos: new[] { (10, promo) });
            var items = new List<EnrichedItemDto> { CreateItem(productId: 10, quantity: qty, salePrice: 100m) };

            // Act
            var result = await _sut.ApplyPromotionsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data![0].PromoDiscountBaseYER.Should().Be(expectedDiscount);
            result.Data[0].AppliedPromoID.Should().Be(shouldApply ? 12 : null);
        }

        // يفحص استبعاد أي عرض ذي نوع غير معروف (ينتج خصماً صفرياً)
        [Fact]
        public async Task ApplyPromotionsAsync_WhenPromoTypeIsUnknown_ShouldExcludePromo()
        {
            // Arrange
            var unknownPromo = CreatePromo(
                promoId: 13,
                type: "UNKNOWN_TYPE",
                rules: new() { new(ThresholdValue: 1m, RewardValue: 50m) });

            SetupPromoLookups(productPromos: new[] { (10, unknownPromo) });
            var items = new List<EnrichedItemDto> { CreateItem(productId: 10, quantity: 2m, salePrice: 500m) };

            // Act
            var result = await _sut.ApplyPromotionsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data![0].PromoDiscountBaseYER.Should().Be(0m);
            result.Data[0].AppliedPromoID.Should().BeNull();
        }

        #endregion

        #region 3. هرمية الأقسام، الشرائح المتعددة، وحل النزاعات (Priority & Fallback)

        // يفحص البحث الهرمي للأقسام: تطبيق عرض مرتبط بالقسم الجدّ/الأب على صنف يتبع قسماً فرعياً
        [Fact]
        public async Task ApplyPromotionsAsync_WhenPromoAttachedToAncestorCategory_ShouldApplyToChildCategoryItem()
        {
            // Arrange: القسم الفرعي 30 -> الأب 20 -> الجد 10، والعرض مربوط بالجد 10
            _categoryCacheMock
                .Setup(c => c.GetAncestorsAndSelfAsync(30))
                .ReturnsAsync(new List<int> { 30, 20, 10 });

            var grandParentPromo = CreatePromo(
                promoId: 20,
                type: PromoTypes.PercentDiscount,
                rules: new() { new(ThresholdValue: 1m, RewardValue: 10m) });

            SetupPromoLookups(categoryPromos: new[] { (10, grandParentPromo) });
            var items = new List<EnrichedItemDto> { CreateItem(productId: 50, categoryId: 30, quantity: 1m, salePrice: 1000m) };

            // Act
            var result = await _sut.ApplyPromotionsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data![0].AppliedPromoID.Should().Be(20);
            result.Data[0].PromoDiscountBaseYER.Should().Be(100m);
        }

        // يفحص إزالة التكرار عند ارتباط نفس العرض بالمنتج وبالقسم في آن واحد دون مضاعفة الخصم
        [Fact]
        public async Task ApplyPromotionsAsync_WhenSamePromoAttachedToBothProductAndCategory_ShouldDeduplicateAndApplyOnce()
        {
            // Arrange
            var sharedPromo = CreatePromo(
                promoId: 21,
                type: PromoTypes.FixedDiscount,
                rules: new() { new(ThresholdValue: 1m, RewardValue: 150m) });

            SetupPromoLookups(
                productPromos: new[] { (10, sharedPromo) },
                categoryPromos: new[] { (1, sharedPromo) });

            var items = new List<EnrichedItemDto> { CreateItem(productId: 10, categoryId: 1, quantity: 1m, salePrice: 1000m) };

            // Act
            var result = await _sut.ApplyPromotionsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data![0].AppliedPromoID.Should().Be(21);
            result.Data[0].PromoDiscountBaseYER.Should().Be(150m);
        }

        // يفحص اختيار أعلى شريحة كمية مؤهلة داخل نفس العرض (Tiered Rules)
        [Fact]
        public async Task ApplyPromotionsAsync_WhenPromoHasMultipleThresholdRules_ShouldSelectHighestEligibleRule()
        {
            // Arrange: من 2 حبة (5%)، من 5 حبات (15%)، من 10 حبات (25%) -> العميل أخذ 6 حبات بسعر 100 = 600 -> يفوز 15% = 90
            var tieredPromo = CreatePromo(
                promoId: 22,
                type: PromoTypes.PercentDiscount,
                rules: new()
                {
                new(ThresholdValue: 2m, RewardValue: 5m),
                new(ThresholdValue: 5m, RewardValue: 15m),
                new(ThresholdValue: 10m, RewardValue: 25m)
                });

            SetupPromoLookups(productPromos: new[] { (10, tieredPromo) });
            var items = new List<EnrichedItemDto> { CreateItem(productId: 10, quantity: 6m, salePrice: 100m) };

            // Act
            var result = await _sut.ApplyPromotionsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data![0].AppliedPromoID.Should().Be(22);
            result.Data[0].PromoDiscountBaseYER.Should().Be(90m);
        }

        // يفحص حسم النزاع بين عرضين وفق الأولوية (الرقم الأصغر له أولوية أعلى حتى لو كان خصمه أقل)
        [Fact]
        public async Task ApplyPromotionsAsync_WhenTwoPromosCompeteWithDifferentPriorities_ShouldPickHigherPriorityPromo()
        {
            // Arrange: العرض 30 أولويته 1 (خصم 100)، والعرض 31 أولويته 2 (خصم 400) -> يفوز 30
            var highPriorityPromo = CreatePromo(30, PromoTypes.FixedDiscount, priority: 1, rules: new() { new(1m, 100m) });
            var lowPriorityPromo = CreatePromo(31, PromoTypes.FixedDiscount, priority: 2, rules: new() { new(1m, 400m) });

            SetupPromoLookups(productPromos: new[] { (10, lowPriorityPromo), (10, highPriorityPromo) });
            var items = new List<EnrichedItemDto> { CreateItem(productId: 10, quantity: 1m, salePrice: 1000m) };

            // Act
            var result = await _sut.ApplyPromotionsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data![0].AppliedPromoID.Should().Be(30);
            result.Data[0].PromoDiscountBaseYER.Should().Be(100m);
        }

        // يفحص حسم النزاع عند تساوي الأولوية لصالح العرض الذي يمنح العميل خصماً أكبر
        [Fact]
        public async Task ApplyPromotionsAsync_WhenTwoPromosHaveEqualPriority_ShouldPickLargerDiscount()
        {
            // Arrange: كلاهما أولوية 1 -> العرض 40 يعطي 150، والعرض 41 يعطي 20% من 1000 = 200 -> يفوز 41
            var promoA = CreatePromo(40, PromoTypes.FixedDiscount, priority: 1, rules: new() { new(1m, 150m) });
            var promoB = CreatePromo(41, PromoTypes.PercentDiscount, priority: 1, rules: new() { new(1m, 20m) });

            SetupPromoLookups(productPromos: new[] { (10, promoA), (10, promoB) });
            var items = new List<EnrichedItemDto> { CreateItem(productId: 10, quantity: 1m, salePrice: 1000m) };

            // Act
            var result = await _sut.ApplyPromotionsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data![0].AppliedPromoID.Should().Be(41);
            result.Data[0].PromoDiscountBaseYER.Should().Be(200m);
        }

        // يفحص استبعاد عرض BOGO غير المكتمل (رغم أولويته الأعلى) والسماح لعرض بديل ذي أولوية أقل بالفوز
        [Fact]
        public async Task ApplyPromotionsAsync_WhenHigherPriorityBogoIsIncomplete_ShouldFallbackToNextEligiblePromo()
        {
            // Arrange:
            // العرض 50: BOGO (اشترِ 2+1) أولوية 1، والعميل اشترى 2 فقط -> TempDiscount = 0 -> يُستبعد!
            // العرض 51: خصم 10% أولوية 2 -> على 2 × 500 = 1000 -> يعطي 100 -> يجب أن يفوز!
            var incompleteBogo = CreatePromo(50, PromoTypes.BOGO, priority: 1, rules: new() { new(2m, 1m) });
            var fallbackPercent = CreatePromo(51, PromoTypes.PercentDiscount, priority: 2, rules: new() { new(1m, 10m) });

            SetupPromoLookups(productPromos: new[] { (10, incompleteBogo), (10, fallbackPercent) });
            var items = new List<EnrichedItemDto> { CreateItem(productId: 10, quantity: 2m, salePrice: 500m) };

            // Act
            var result = await _sut.ApplyPromotionsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data![0].AppliedPromoID.Should().Be(51);
            result.Data[0].PromoDiscountBaseYER.Should().Be(100m);
        }

        // يفحص كفاءة الأداء بعدم تكرار استدعاء كاش أجداد الأقسام عند وجود أكثر من صنف بنفس رقم القسم
        [Fact]
        public async Task ApplyPromotionsAsync_WhenMultipleItemsShareSameCategory_ShouldFetchCategoryAncestorsOnlyOnce()
        {
            // Arrange
            var items = new List<EnrichedItemDto>
        {
            CreateItem(unitId: 1, productId: 10, categoryId: 5),
            CreateItem(unitId: 2, productId: 11, categoryId: 5)
        };

            // Act
            var result = await _sut.ApplyPromotionsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            _categoryCacheMock.Verify(c => c.GetAncestorsAndSelfAsync(5), Times.Once);
        }

        #endregion

        #region Helpers & Builders (دوال مساعدة لتجهيز البيانات)

        private void SetupPromoLookups(
            IEnumerable<(int ProductId, CachedPromotionDto Promo)>? productPromos = null,
            IEnumerable<(int CategoryId, CachedPromotionDto Promo)>? categoryPromos = null)
        {
            var productLookup = (productPromos ?? Enumerable.Empty<(int, CachedPromotionDto)>())
                .ToLookup(x => x.ProductId, x => x.Promo);

            var categoryLookup = (categoryPromos ?? Enumerable.Empty<(int, CachedPromotionDto)>())
                .ToLookup(x => x.CategoryId, x => x.Promo);

            _promoCacheMock
                .Setup(c => c.GetPromotionsLookupsAsync())
                .ReturnsAsync(new PromoLookupsData(productLookup, categoryLookup));
        }

        private CachedPromotionDto CreatePromo(
            int promoId,
            string type,
            int priority = 1,
            DateTime? start = null,
            DateTime? end = null,
            List<CachedPromoRuleDto>? rules = null) =>
            new(
                PromoId: promoId,
                Priority: priority,
                PromoTypeName: type,
                StartDate: start ?? _fixedNow.AddDays(-1),
                EndDate: end ?? _fixedNow.AddDays(1),
                Rules: rules ?? new List<CachedPromoRuleDto>());

        private static EnrichedItemDto CreateItem(
            int unitId = 1,
            int productId = 10,
            int categoryId = 1,
            decimal quantity = 1m,
            decimal salePrice = 500m,
            int currencyId = CurrencyConsts.YER) =>
            new(
                UnitId: unitId,
                Quantity: quantity,
                ProductID: productId,
                CategoryID: categoryId,
                SalePrice: salePrice,
                PiecesPerUnit: 1m,
                IsReturnable: true,
                CurrencyID: currencyId,
                TaxClassID: 1,
                TaxCalculationType: TaxCalculationTypes.Percentage,
                CurrentCost: 300m);

        #endregion
    }
}
