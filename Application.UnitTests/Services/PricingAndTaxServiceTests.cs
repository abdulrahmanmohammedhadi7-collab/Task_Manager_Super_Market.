

using Application.Common.Models;
using Application.DTOs.Application.Features.Orders.DTOs;
using Application.Interfaces.Services;
using Application.Services;
using Domain.Constants;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Services
{
    public class PricingAndTaxServiceTests
    {
        private readonly Mock<ITaxCacheService> _taxCacheMock;
        private readonly Mock<ISettingsCacheService> _settingsCacheMock;
        private readonly PricingAndTaxService _sut;

        public PricingAndTaxServiceTests()
        {
            _taxCacheMock = new Mock<ITaxCacheService>();
            _settingsCacheMock = new Mock<ISettingsCacheService>();

            // التجهيز الافتراضي: تعطيل الجبر لـ 100 ريال في اختبارات التسعير العادية لعزل الحسابات
            SetupRoundingSetting(enabled: false);

            // التجهيز الافتراضي لفئات الضرائب في الكاش
            SetupTaxes(new Dictionary<int, TaxCacheItem>
            {
                [1] = CreateTaxCacheItem(0m, TaxCalculationTypes.Percentage),   // معفى 0%
                [2] = CreateTaxCacheItem(15m, TaxCalculationTypes.Percentage),  // ضريبة 15%
                [3] = CreateTaxCacheItem(10m, TaxCalculationTypes.Percentage),  // ضريبة 10%
                [4] = CreateTaxCacheItem(0.5m, TaxCalculationTypes.Fixed),      // ضريبة ثابتة 0.5 لكل وحدة
                [5] = CreateTaxCacheItem(130m, TaxCalculationTypes.Fixed)       // ضريبة ثابتة عالية لاختبار حالة حدية
            });

            _sut = new PricingAndTaxService(_taxCacheMock.Object, _settingsCacheMock.Object);
        }

        #region 1. القسم الأول: فحوصات الرفض الأولية وحماية Zero-Trust

        // يفحص رفض الحساب وإرجاع فشل إذا كانت قائمة الأصناف null دون استدعاء كاش الضرائب
        [Fact]
        public async Task CalculateTotalsAsync_WhenPromotedItemsIsNull_ShouldReturnFailure()
        {
            // Act
            var result = await _sut.CalculateTotalsAsync(null!, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("لا توجد أصناف");
            _taxCacheMock.Verify(t => t.GetActiveTaxesAsync(), Times.Never);
        }

        // يفحص رفض الحساب إذا كانت قائمة الأصناف فارغة دون استدعاء كاش الضرائب
        [Fact]
        public async Task CalculateTotalsAsync_WhenPromotedItemsIsEmpty_ShouldReturnFailure()
        {
            // Act
            var result = await _sut.CalculateTotalsAsync(new List<EnrichedItemDto>(), new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("لا توجد أصناف");
            _taxCacheMock.Verify(t => t.GetActiveTaxesAsync(), Times.Never);
        }

        // يفحص فشل العملية إذا لم توجد أي فئات ضريبية مفعلة في الكاش (فارغ أو null)
        [Fact]
        public async Task CalculateTotalsAsync_WhenActiveTaxesIsEmpty_ShouldReturnFailure()
        {
            // Arrange
            SetupTaxes(new Dictionary<int, TaxCacheItem>());
            var items = new List<EnrichedItemDto> { CreateItem() };

            // Act
            var result = await _sut.CalculateTotalsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("لا توجد فئات ضريبية مفعلة");
        }

        // يفحص رفض الصنف إذا كانت كميته صفراً أو سالبة
        [Theory]
        [InlineData(0)]
        [InlineData(-3)]
        public async Task CalculateTotalsAsync_WhenItemQuantityIsZeroOrNegative_ShouldReturnFailure(decimal quantity)
        {
            // Arrange
            var items = new List<EnrichedItemDto> { CreateItem(quantity: quantity) };

            // Act
            var result = await _sut.CalculateTotalsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("يجب أن تكون أكبر من الصفر");
        }

        // يفحص رفض الصنف إذا لم يكن له سعر تكلفة مسجل (صفر أو سالب)
        [Theory]
        [InlineData(0)]
        [InlineData(-10)]
        public async Task CalculateTotalsAsync_WhenItemCurrentCostIsZeroOrNegative_ShouldReturnFailure(decimal cost)
        {
            // Arrange
            var items = new List<EnrichedItemDto> { CreateItem(currentCost: cost) };

            // Act
            var result = await _sut.CalculateTotalsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("ليس له سعر تكلفة");
        }

        // يفحص رفض الصنف إذا كانت فئته الضريبية غير موجودة في كاش الضرائب الفعالة
        [Fact]
        public async Task CalculateTotalsAsync_WhenTaxClassNotFoundInCache_ShouldReturnFailure()
        {
            // Arrange
            var items = new List<EnrichedItemDto> { CreateItem(taxClassId: 999) };

            // Act
            var result = await _sut.CalculateTotalsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("فئة ضريبية ليس لها سعر مُفعل");
        }

        // يفحص رفض الصنف إذا كان سعر بيعه صفراً أو سالباً
        [Theory]
        [InlineData(0)]
        [InlineData(-50)]
        public async Task CalculateTotalsAsync_WhenSalePriceIsZeroOrNegative_ShouldReturnFailure(decimal salePrice)
        {
            // Arrange
            var items = new List<EnrichedItemDto> { CreateItem(salePrice: salePrice) };

            // Act
            var result = await _sut.CalculateTotalsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("غير مسعّر");
        }

        // يفحص رفض الصنف ذي العملة الأجنبية إذا لم يوجد له سعر صرف مفعل أو كان سعر الصرف صفراً/سالباً
        [Theory]
        [InlineData(false, 0)]   // العملة غير موجودة في القاموس أصلاً
        [InlineData(true, 0)]    // سعر الصرف يساوي صفراً
        [InlineData(true, -530)] // سعر الصرف سالب
        public async Task CalculateTotalsAsync_WhenForeignCurrencyExchangeRateIsMissingOrInvalid_ShouldReturnFailure(
            bool includeKey, decimal rate)
        {
            // Arrange
            const int foreignCurrencyId = 2;
            var rates = new Dictionary<int, decimal>();
            if (includeKey) rates[foreignCurrencyId] = rate;

            var items = new List<EnrichedItemDto> { CreateItem(currencyId: foreignCurrencyId) };

            // Act
            var result = await _sut.CalculateTotalsAsync(items, rates);

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("لا يوجد سعر صرف مفعل وصالح");
        }

        #endregion

        #region 2. القسم الثاني: حسابات التسعير والخصم والضريبة والربح والعملات

        // يفحص الحساب الصحيح لصنف بالريال اليمني مع ضريبة نسبة مئوية (15%) بدون خصم والتحقق من جميع اللقطات والمجاميع
        [Fact]
        public async Task CalculateTotalsAsync_WhenYemeniItemWithPercentageTax_ShouldCalculateTotalsTaxAndProfitAccurately()
        {
            // Arrange: 2 × 500 = 1000، التكلفة 2 × 350 = 700، الضريبة 15% = 150، الصافي = 1150، الربح = 300
            var items = new List<EnrichedItemDto>
        {
            CreateItem(unitId: 10, quantity: 2m, salePrice: 500m, currentCost: 350m,
                taxClassId: 2, taxType: TaxCalculationTypes.Percentage)
        };

            // Act
            var result = await _sut.CalculateTotalsAsync(items, new Dictionary<int, decimal>());

            // Assert: المجاميع الكلية للفاتورة
            result.IsSuccess.Should().BeTrue();
            result.Data!.TotalAmountYER.Should().Be(1150m);
            result.Data.TotalTaxAmountYER.Should().Be(150m);
            result.Data.TotalDiscountAmountYER.Should().Be(0m);
            result.Data.TotalCostYER.Should().Be(700m);

            // Assert: تفاصيل السطر ولقطة الضريبة
            result.Data.ProcessedItems.Should().ContainSingle();
            var line = result.Data.ProcessedItems[0];
            line.ExchangeRate.Should().Be(1m);
            line.TaxTypeSnapshot.Should().Be(TaxCalculationTypes.Percentage);
            line.TaxValueSnapshot.Should().Be(15m);
            line.TaxAmountYER.Should().Be(150m);
            line.SubTotalBaseYER.Should().Be(1150m);
            line.ProfitAmountYER.Should().Be(300m);
            line.IsFreeItem.Should().BeFalse();
        }

        // يفحص الحساب الصحيح لصنف بعملة أجنبية مع ضريبة ثابتة (Fixed) وضرب السعر والضريبة بسعر الصرف
        [Fact]
        public async Task CalculateTotalsAsync_WhenForeignCurrencyItemWithFixedTax_ShouldConvertPriceAndTaxUsingExchangeRate()
        {
            // Arrange:
            // الكمية 3، السعر 2 دولار، الصرف 530 -> الإجمالي 3180 يمني
            // التكلفة 3 × 500 = 1500 يمني
            // الضريبة الثابتة 0.5 دولار للوحدة -> 3 × 0.5 × 530 = 795 يمني
            // الصافي = 3180 + 795 = 3975، الربح = 3180 - 1500 = 1680
            const int foreignCurrencyId = 2;
            var rates = new Dictionary<int, decimal> { [foreignCurrencyId] = 530m };

            var items = new List<EnrichedItemDto>
        {
            CreateItem(quantity: 3m, salePrice: 2m, currentCost: 500m,
                currencyId: foreignCurrencyId, taxClassId: 4, taxType: TaxCalculationTypes.Fixed)
        };

            // Act
            var result = await _sut.CalculateTotalsAsync(items, rates);

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data!.TotalAmountYER.Should().Be(3975m);
            result.Data.TotalTaxAmountYER.Should().Be(795m);
            result.Data.TotalCostYER.Should().Be(1500m);

            var line = result.Data.ProcessedItems[0];
            line.ExchangeRate.Should().Be(530m);
            line.ProfitAmountYER.Should().Be(1680m);
        }

        // يفحص تطبيق الخصم الترويجي قبل حساب الضريبة النسبية والتأكد من خصمه من الربح
        [Fact]
        public async Task CalculateTotalsAsync_WhenPromotionalDiscountApplied_ShouldCalculatePercentageTaxOnNetAfterDiscount()
        {
            // Arrange: السعر 1000، الخصم 200 -> الصافي قبل الضريبة 800 -> ضريبة 10% = 80 (وليس 100) -> الصافي 880، الربح 800-600 = 200
            var items = new List<EnrichedItemDto>
        {
            CreateItem(quantity: 1m, salePrice: 1000m, currentCost: 600m,
                taxClassId: 3, taxType: TaxCalculationTypes.Percentage,
                promoDiscountBaseYER: 200m, appliedPromoId: 55)
        };

            // Act
            var result = await _sut.CalculateTotalsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data!.TotalDiscountAmountYER.Should().Be(200m);
            result.Data.TotalTaxAmountYER.Should().Be(80m);
            result.Data.TotalAmountYER.Should().Be(880m);

            var line = result.Data.ProcessedItems[0];
            line.PromoId.Should().Be(55);
            line.ProfitAmountYER.Should().Be(200m);
            line.IsFreeItem.Should().BeFalse();
        }

        // يفحص الحماية ضد الخصم السالب بتحويله إلى صفر دون التأثير على قيمة الصنف
        [Fact]
        public async Task CalculateTotalsAsync_WhenPromoDiscountIsNegative_ShouldSanitizeDiscountToZero()
        {
            // Arrange
            var items = new List<EnrichedItemDto>
        {
            CreateItem(quantity: 1m, salePrice: 500m, currentCost: 300m,
                taxClassId: 1, promoDiscountBaseYER: -75m)
        };

            // Act
            var result = await _sut.CalculateTotalsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data!.TotalDiscountAmountYER.Should().Be(0m);
            result.Data.TotalAmountYER.Should().Be(500m);
        }

        // يفحص قص الخصم إذا تجاوز قيمة الصنف واعتبار الصنف مجانياً بالكامل وتصفير الضريبة الثابتة عليه
        [Fact]
        public async Task CalculateTotalsAsync_WhenPromoDiscountExceedsGrossValue_ShouldCapDiscountMarkFreeAndZeroFixedTax()
        {
            // Arrange: قيمة الصنف 1000 والخصم 1500 وعليه ضريبة ثابتة -> يُقيد الخصم بـ 1000، الصنف مجاني، الضريبة = 0، الصافي = 0
            var items = new List<EnrichedItemDto>
        {
            CreateItem(quantity: 1m, salePrice: 1000m, currentCost: 700m,
                taxClassId: 5, taxType: TaxCalculationTypes.Fixed, promoDiscountBaseYER: 1500m)
        };

            // Act
            var result = await _sut.CalculateTotalsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data!.TotalDiscountAmountYER.Should().Be(1000m);
            result.Data.TotalTaxAmountYER.Should().Be(0m);
            result.Data.TotalAmountYER.Should().Be(0m);

            var line = result.Data.ProcessedItems[0];
            line.IsFreeItem.Should().BeTrue();
            line.SubTotalBaseYER.Should().Be(0m);
            line.ProfitAmountYER.Should().Be(-700m); // خسارة التكلفة لأن الصنف هدية مجانية
        }

        #endregion

        #region 3. القسم الثالث: الجبر المحاسبي الآلي لأقرب 100 ريال وتوزيع الفارق

        // يفحص بقاء الإجمالي بالكسور كما هو عند تعطيل خيار الجبر الآلي في الإعدادات
        [Fact]
        public async Task CalculateTotalsAsync_WhenRounding100IsDisabled_ShouldKeepExactUnroundedTotal()
        {
            // Arrange
            SetupRoundingSetting(enabled: false);
            var items = new List<EnrichedItemDto>
        {
            CreateItem(quantity: 1m, salePrice: 1234.50m, currentCost: 800m, taxClassId: 1)
        };

            // Act
            var result = await _sut.CalculateTotalsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data!.TotalAmountYER.Should().Be(1234.50m);
            result.Data.TotalDiscountAmountYER.Should().Be(0m);
        }

        // يفحص الجبر للأسفل (فارق سالب) وامتصاص الفارق كخصم إضافي على أكبر صنف غير مجاني وتطابق الرأس مع التفاصيل
        [Fact]
        public async Task CalculateTotalsAsync_WhenRounding100DownWithFreeAndPaidItems_ShouldSkipFreeItemAndDistributeDiscountToLargestPaidItem()
        {
            // Arrange:
            // الصنف 1: مجاني (سعر 500، خصم 500 -> صافي 0)
            // الصنف 2: مدفوع كبير (سعر 1030، تكلفة 700 -> صافي 1030)
            // الصنف 3: مدفوع صغير (سعر 210، تكلفة 150 -> صافي 210)
            // الإجمالي قبل الجبر = 1240 -> يُجبر لـ 1200 (فارق -40 يُخصم من الصنف 2)
            SetupRoundingSetting(enabled: true);
            var items = new List<EnrichedItemDto>
        {
            CreateItem(unitId: 1, salePrice: 500m, currentCost: 300m, taxClassId: 1, promoDiscountBaseYER: 500m),
            CreateItem(unitId: 2, salePrice: 1030m, currentCost: 700m, taxClassId: 1),
            CreateItem(unitId: 3, salePrice: 210m, currentCost: 150m, taxClassId: 1)
        };

            // Act
            var result = await _sut.CalculateTotalsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data!.TotalAmountYER.Should().Be(1200m);
            result.Data.TotalDiscountAmountYER.Should().Be(540m); // 500 ترويجي + 40 جبر

            // الصنف المجاني لم يُلمس
            result.Data.ProcessedItems[0].DiscountAmount.Should().Be(500m);
            result.Data.ProcessedItems[0].SubTotalBaseYER.Should().Be(0m);

            // الصنف الأكبر امتص كامل الـ 40 ريال
            result.Data.ProcessedItems[1].DiscountAmount.Should().Be(40m);
            result.Data.ProcessedItems[1].SubTotalBaseYER.Should().Be(990m);
            result.Data.ProcessedItems[1].ProfitAmountYER.Should().Be(290m); // (1030 - 700) - 40

            // الصنف الصغير لم يُلمس
            result.Data.ProcessedItems[2].SubTotalBaseYER.Should().Be(210m);

            // ضمان تطابق الرأس مع مجموع التفاصيل 100%
            result.Data.TotalAmountYER.Should().Be(result.Data.ProcessedItems.Sum(x => x.SubTotalBaseYER));
        }

        // يفحص الجبر للأعلى (فارق موجب) وإضافة الفارق إلى صافي وربح أكبر صنف دون المساس بالخصومات أو الضرائب
        [Fact]
        public async Task CalculateTotalsAsync_WhenRounding100Up_ShouldAddDifferenceToLargestItemSubTotalAndProfit()
        {
            // Arrange: 260 + 1000 = 1260 -> يُجبر للأعلى إلى 1300 (فارق +40 يُضاف للصنف الثاني الأكبر)
            SetupRoundingSetting(enabled: true);
            var items = new List<EnrichedItemDto>
        {
            CreateItem(unitId: 1, salePrice: 260m, currentCost: 150m, taxClassId: 1),
            CreateItem(unitId: 2, salePrice: 1000m, currentCost: 700m, taxClassId: 1)
        };

            // Act
            var result = await _sut.CalculateTotalsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data!.TotalAmountYER.Should().Be(1300m);
            result.Data.TotalDiscountAmountYER.Should().Be(0m);

            result.Data.ProcessedItems[0].SubTotalBaseYER.Should().Be(260m);
            result.Data.ProcessedItems[1].SubTotalBaseYER.Should().Be(1040m);
            result.Data.ProcessedItems[1].ProfitAmountYER.Should().Be(340m); // (1000 - 700) + 40

            // ضمان تطابق الرأس مع مجموع التفاصيل 100%
            result.Data.TotalAmountYER.Should().Be(result.Data.ProcessedItems.Sum(x => x.SubTotalBaseYER));
        }

        // يفحص عدم تعديل أي صنف عندما يكون إجمالي الفاتورة من مضاعفات 100 ريال أصلاً
        [Fact]
        public async Task CalculateTotalsAsync_WhenRounding100EnabledAndTotalIsExactMultipleOf100_ShouldNotModifyItems()
        {
            // Arrange
            SetupRoundingSetting(enabled: true);
            var items = new List<EnrichedItemDto>
        {
            CreateItem(unitId: 1, salePrice: 1500m, currentCost: 1000m, taxClassId: 1)
        };

            // Act
            var result = await _sut.CalculateTotalsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data!.TotalAmountYER.Should().Be(1500m);
            result.Data.TotalDiscountAmountYER.Should().Be(0m);
            result.Data.ProcessedItems[0].ProfitAmountYER.Should().Be(500m);
        }

        // يفحص بقاء إجمالي رأس الفاتورة مطابقاً لمجموع التفاصيل حتى لو لم تستطع الأصناف امتصاص كامل فارق الجبر السالب (اختبار للإصلاح رقم 5)
        [Fact]
        public async Task CalculateTotalsAsync_WhenRoundingDownCannotBeFullyAbsorbed_ShouldKeepHeaderEqualToSumOfDetails()
        {
            // Arrange:
            // السعر 100، الخصم الترويجي 90 (يتبقى 10 فقط متاحة كخصم إضافي وفق القيد)
            // الضريبة الثابتة = 130 -> الصافي قبل الجبر = 10 + 130 = 140
            // الجبر يطلب تخفيض -40، لكن الصنف يستطيع امتصاص 10 فقط -> الصافي يصبح 130
            SetupRoundingSetting(enabled: true);
            var items = new List<EnrichedItemDto>
        {
            CreateItem(unitId: 1, quantity: 1m, salePrice: 100m, currentCost: 50m,
                taxClassId: 5, taxType: TaxCalculationTypes.Fixed, promoDiscountBaseYER: 90m)
        };

            // Act
            var result = await _sut.CalculateTotalsAsync(items, new Dictionary<int, decimal>());

            // Assert
            result.IsSuccess.Should().BeTrue();
            result.Data!.ProcessedItems[0].DiscountAmount.Should().Be(100m);
            result.Data.ProcessedItems[0].SubTotalBaseYER.Should().Be(130m);

            // الأهم: الرأس يساوي 130 (مجموع التفاصيل الفعلي) وليس 100!
            result.Data.TotalAmountYER.Should().Be(130m);
            result.Data.TotalAmountYER.Should().Be(result.Data.ProcessedItems.Sum(x => x.SubTotalBaseYER));
        }

        #endregion

        #region Helpers & Builders (دوال مساعدة لتجهيز البيانات)

        private void SetupTaxes(Dictionary<int, TaxCacheItem> taxes)
        {
            _taxCacheMock
                .Setup(t => t.GetActiveTaxesAsync())
                .ReturnsAsync(taxes);
        }

        private void SetupRoundingSetting(bool enabled)
        {
            _settingsCacheMock
                .Setup(s => s.GetBoolAsync(SettingKeys.EnableRounding100, It.IsAny<bool>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(enabled);
        }

        private static TaxCacheItem CreateTaxCacheItem(
            decimal ratePercentage,
            string calculationType = TaxCalculationTypes.Percentage) =>
            new(RatePercentage: ratePercentage, CalculationType: calculationType);

        private static EnrichedItemDto CreateItem(
            int unitId = 1,
            decimal quantity = 1m,
            int productId = 10,
            int categoryId = 1,
            decimal salePrice = 500m,
            decimal piecesPerUnit = 1m,
            bool isReturnable = true,
            int currencyId = CurrencyConsts.YER,
            int taxClassId = 1,
            string taxType = TaxCalculationTypes.Percentage,
            decimal currentCost = 300m,
            decimal promoDiscountBaseYER = 0m,
            int? appliedPromoId = null) =>
            new(
                UnitId: unitId,
                Quantity: quantity,
                ProductID: productId,
                CategoryID: categoryId,
                SalePrice: salePrice,
                PiecesPerUnit: piecesPerUnit,
                IsReturnable: isReturnable,
                CurrencyID: currencyId,
                TaxClassID: taxClassId,
                TaxCalculationType: taxType,
                CurrentCost: currentCost,
                PromoDiscountBaseYER: promoDiscountBaseYER,
                AppliedPromoID: appliedPromoId);

        #endregion
    }
}
