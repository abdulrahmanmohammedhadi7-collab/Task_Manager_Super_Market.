using Application.DTOs.Orders;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;
using System.Linq.Expressions;

namespace Application.UnitTests.Services
{
    public class InventoryServiceTests
    {
        private readonly Mock<IGenericRepository<InventoryLog>> _inventoryLogRepoMock;
        private readonly Mock<IGenericRepository<InventoryBalance>> _inventoryBalanceRepoMock;
        private readonly Mock<IDateTimeProvider> _dateTimeMock;
        private readonly InventoryService _sut; // System Under Test

        private readonly DateTime _fixedNow = new(2026, 3, 25, 14, 30, 0);

        // تهيئة بيئة الاختبارات وإنشاء Mock للمستودعات ومزود الوقت،
        // وتثبيت وقت محدد لضمان نتائج متوقعة، ثم إنشاء InventoryService للاختبار.
        public InventoryServiceTests()
        {
            _inventoryLogRepoMock = new Mock<IGenericRepository<InventoryLog>>();
            _inventoryBalanceRepoMock = new Mock<IGenericRepository<InventoryBalance>>();
            _dateTimeMock = new Mock<IDateTimeProvider>();

            _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);

            _sut = new InventoryService(
                _inventoryLogRepoMock.Object,
                _inventoryBalanceRepoMock.Object,
                _dateTimeMock.Object);
        }

        #region 1. Validation & Guard Clauses

        [Fact]
        // اختبار التأكد من رفض عملية الخصم عندما تكون قائمة المنتجات null،
        // مع التحقق من عدم استدعاء أي مستودع لجلب الأرصدة أو إضافة حركات المخزون.
        public async Task DeductStockForSaleAsync_WhenSoldItemsIsNull_ShouldReturnFailureAndNotTouchRepositories()
        {
            // Act
            var result = await _sut.DeductStockForSaleAsync(orderId: 1, locationId: 1, cashierId: 5, soldItems: null!);

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.StatusCode.Should().Be(400);
            result.ErrorMessage.Should().Contain("لا توجد أصناف");

            _inventoryBalanceRepoMock.Verify(
                r => r.GetListTrackedAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>()),
                Times.Never);
            _inventoryLogRepoMock.Verify(r => r.AddAsync(It.IsAny<InventoryLog>()), Times.Never);
        }

        [Fact]
        // اختبار التأكد من رفض عملية الخصم عندما تكون قائمة المنتجات فارغة،
        // مع التحقق من عدم تنفيذ أي عمليات على المستودعات.
        public async Task DeductStockForSaleAsync_WhenSoldItemsIsEmpty_ShouldReturnFailureAndNotTouchRepositories()
        {
            // Arrange
            var emptyItems = new List<ProcessedOrderItem>();

            // Act
            var result = await _sut.DeductStockForSaleAsync(1, 1, 5, emptyItems);

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("لا توجد أصناف");

            _inventoryBalanceRepoMock.Verify(
                r => r.GetListTrackedAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>()),
                Times.Never);
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(-2, 1)]
        [InlineData(1, 0)]
        [InlineData(1, -5)]
        // اختبار التحقق من رفض المنتجات التي تحتوي على كمية أو معامل تحويل (PiecesPerUnit)
        // يساوي صفراً أو أقل منه، باستخدام عدة حالات اختبارية (Theory).
        public async Task DeductStockForSaleAsync_WhenQuantityOrPiecesPerUnitIsZeroOrNegative_ShouldReturnFailure(
            decimal quantity, decimal piecesPerUnit)
        {
            // Arrange
            var items = new List<ProcessedOrderItem>
        {
            CreateSoldItem(productId: 10, quantity: quantity, piecesPerUnit: piecesPerUnit)
        };

            // Act
            var result = await _sut.DeductStockForSaleAsync(1, 1, 5, items);

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("أكبر من الصفر");

            _inventoryBalanceRepoMock.Verify(
                r => r.GetListTrackedAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>()),
                Times.Never);
        }

        #endregion

        #region 2. Insufficient Stock & Business Rules (No Negative Inventory)

        [Fact]
        // اختبار التأكد من رفض البيع عندما لا يوجد رصيد للمنتج في الفرع المحدد،
        // حتى لو كان المنتج يمتلك رصيداً في فرع آخر، مع التأكد من عدم تأثر رصيد الفرع الآخر.
        public async Task DeductStockForSaleAsync_WhenProductHasNoBalanceInBranch_ShouldReturnFailure()
        {
            // Arrange: المنتج متوفر في الفرع 2 فقط، لكن البيع في الفرع 1
            var branch2Balance = CreateBalance(locationId: 2, productId: 10, quantity: 100m);
            SetupExistingBalances(branch2Balance);

            var items = new List<ProcessedOrderItem>
        {
            CreateSoldItem(productId: 10, quantity: 1m, piecesPerUnit: 1m)
        };

            // Act
            var result = await _sut.DeductStockForSaleAsync(orderId: 50, locationId: 1, cashierId: 5, items);

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("10").And.Contain("0");
            branch2Balance.Quantity.Should().Be(100m); // لم يتأثر رصيد الفرع الآخر
            _inventoryLogRepoMock.Verify(r => r.AddAsync(It.IsAny<InventoryLog>()), Times.Never);
        }

        [Fact]
        // اختبار التأكد من رفض البيع عندما تكون الكمية المطلوبة أكبر من الرصيد المتاح،
        // مع التحقق من عدم تعديل الرصيد أو إنشاء أي سجلات لحركة المخزون.
        public async Task DeductStockForSaleAsync_WhenAvailableStockIsInsufficient_ShouldReturnFailureWithoutModifyingBalanceOrAddingLogs()
        {
            // Arrange
            var balance = CreateBalance(locationId: 1, productId: 10, quantity: 5m);
            SetupExistingBalances(balance);

            var items = new List<ProcessedOrderItem>
        {
            CreateSoldItem(productId: 10, quantity: 2m, piecesPerUnit: 3m) // المطلوب 6 حبات
        };

            // Act
            var result = await _sut.DeductStockForSaleAsync(orderId: 50, locationId: 1, cashierId: 5, items);

            // Assert
            result.IsSuccess.Should().BeFalse();
            result.ErrorMessage.Should().Contain("5").And.Contain("6");
            balance.Quantity.Should().Be(5m); // بقي الرصيد سليماً
            _inventoryLogRepoMock.Verify(r => r.AddAsync(It.IsAny<InventoryLog>()), Times.Never);
        }

        [Fact]
        // اختبار التعامل مع تكرار نفس المنتج في الفاتورة بوحدات مختلفة،
        // والتأكد من تجميع الكميات بعد تحويلها للوحدة الأساسية وفحص إجمالي الاحتياج،
        // ورفض العملية بالكامل دون تنفيذ أي خصم جزئي إذا كان الإجمالي أكبر من الرصيد.
        public async Task DeductStockForSaleAsync_WhenSameProductAppearsInMultipleUnitsAndTotalExceedsBalance_ShouldFailWithoutPartialDeduction()
        {
            // Arrange: الرصيد 13. السطر1 = 12 حبة، السطر2 = 2 حبة -> المجموع 14 > 13
            var balance = CreateBalance(locationId: 1, productId: 10, quantity: 13m);
            SetupExistingBalances(balance);

            var items = new List<ProcessedOrderItem>
        {
            CreateSoldItem(productId: 10, unitId: 2, quantity: 1m, piecesPerUnit: 12m), // كرتون
            CreateSoldItem(productId: 10, unitId: 1, quantity: 2m, piecesPerUnit: 1m)   // حبات
        };

            // Act
            var result = await _sut.DeductStockForSaleAsync(orderId: 50, locationId: 1, cashierId: 5, items);

            // Assert
            result.IsSuccess.Should().BeFalse();
            balance.Quantity.Should().Be(13m); // لم يخصم حتى السطر الأول
            _inventoryLogRepoMock.Verify(r => r.AddAsync(It.IsAny<InventoryLog>()), Times.Never);
        }

        #endregion

        #region 3. Happy Path & Edge Cases

        [Fact]
        // اختبار نجاح خصم منتج واحد عند توفر رصيد كافٍ،
        // والتحقق من صحة الرصيد المتبقي وبيانات التعديل،
        // والتأكد من إنشاء سجل حركة مخزون يحتوي على جميع البيانات الصحيحة،
        // مع التحقق من أن الخدمة لا تنفذ الحفظ بنفسها أو تستدعي UpdateAsync.
        public async Task DeductStockForSaleAsync_WhenSingleItemHasSufficientStock_ShouldDeductBalanceAndCreateAccurateLog()
        {
            // Arrange
            const int orderId = 101;
            const int locationId = 1;
            const int cashierId = 7;

            var balance = CreateBalance(locationId: locationId, productId: 10, quantity: 20m);
            SetupExistingBalances(balance);
            var addedLogs = CaptureAddedLogs();

            var items = new List<ProcessedOrderItem>
        {
            CreateSoldItem(productId: 10, unitId: 3, quantity: 2m, piecesPerUnit: 3m) // يخصم 6
        };

            // Act
            var result = await _sut.DeductStockForSaleAsync(orderId, locationId, cashierId, items);

            // Assert: Result & Balance State
            result.IsSuccess.Should().BeTrue();
            result.Data.Should().BeTrue();

            balance.Quantity.Should().Be(14m);
            balance.LastModified.Should().Be(_fixedNow);
            balance.UserModified.Should().Be(cashierId);

            // Assert: InventoryLog State
            addedLogs.Should().ContainSingle();
            var log = addedLogs[0];
            log.UnitId.Should().Be(3);
            log.LocationId.Should().Be(locationId);
            log.OrderId.Should().Be(orderId);
            log.ChangeQuantity.Should().Be(-6m);
            log.BalanceAfterChange.Should().Be(14m);
            log.ReasonTypeId.Should().Be(InventoryReasonConsts.Sale);
            log.LogDate.Should().Be(_fixedNow);
            log.IsActive.Should().BeTrue();
            log.CreatedAt.Should().Be(_fixedNow);
            log.CreatedBy.Should().Be(cashierId);
            log.LastModified.Should().Be(_fixedNow);
            log.UserModified.Should().Be(cashierId);

            // Assert: Behavior (لا يحفظ ولا يستدعي UpdateAsync لأنه يعتمد على EF Tracking و UnitOfWork)
            _inventoryLogRepoMock.Verify(r => r.AddAsync(It.IsAny<InventoryLog>()), Times.Once);
            _inventoryLogRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
            _inventoryBalanceRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
            _inventoryBalanceRepoMock.Verify(r => r.UpdateAsync(It.IsAny<InventoryBalance>()), Times.Never);
        }

        [Fact]
        // اختبار الحالة الحدّية التي تكون فيها الكمية المباعة مساوية تماماً للرصيد المتاح،
        // والتأكد من نجاح العملية والسماح بوصول المخزون إلى صفر دون أن يصبح سالباً.
        public async Task DeductStockForSaleAsync_WhenSoldQuantityEqualsExactAvailableBalance_ShouldSucceedAndLeaveZeroBalance()
        {
            // Arrange (Boundary: 0 مسموح، السالب فقط هو الممنوع)
            var balance = CreateBalance(locationId: 1, productId: 10, quantity: 10m);
            SetupExistingBalances(balance);
            var addedLogs = CaptureAddedLogs();

            var items = new List<ProcessedOrderItem>
        {
            CreateSoldItem(productId: 10, unitId: 1, quantity: 2.5m, piecesPerUnit: 4m) // = 10
        };

            // Act
            var result = await _sut.DeductStockForSaleAsync(orderId: 102, locationId: 1, cashierId: 7, items);

            // Assert
            result.IsSuccess.Should().BeTrue();
            balance.Quantity.Should().Be(0m);
            addedLogs.Should().ContainSingle();
            addedLogs[0].BalanceAfterChange.Should().Be(0m);
            addedLogs[0].ChangeQuantity.Should().Be(-10m);
        }

        [Fact]
        // اختبار بيع نفس المنتج بوحدتين مختلفتين في الفاتورة،
        // والتأكد من تحويل كل وحدة إلى الوحدة الأساسية وخصمها بالتتابع،
        // مع التحقق من أن كل سجل حركة يحتفظ بالرصيد الناتج عن الخصم الخاص به.
        public async Task DeductStockForSaleAsync_WhenSameProductSoldInTwoDifferentUnits_ShouldDeductSequentiallyWithRunningBalanceInLogs()
        {
            // Arrange
            var balance = CreateBalance(locationId: 1, productId: 10, quantity: 20m);
            SetupExistingBalances(balance);
            var addedLogs = CaptureAddedLogs();

            var items = new List<ProcessedOrderItem>
        {
            CreateSoldItem(productId: 10, unitId: 2, quantity: 1m, piecesPerUnit: 12m), // -12 -> يتبقى 8
            CreateSoldItem(productId: 10, unitId: 1, quantity: 2m, piecesPerUnit: 1m)   // -2  -> يتبقى 6
        };

            // Act
            var result = await _sut.DeductStockForSaleAsync(orderId: 103, locationId: 1, cashierId: 7, items);

            // Assert
            result.IsSuccess.Should().BeTrue();
            balance.Quantity.Should().Be(6m);

            addedLogs.Should().HaveCount(2);

            addedLogs[0].UnitId.Should().Be(2);
            addedLogs[0].ChangeQuantity.Should().Be(-12m);
            addedLogs[0].BalanceAfterChange.Should().Be(8m);
            addedLogs[0].LogDate.Should().Be(_fixedNow);

            addedLogs[1].UnitId.Should().Be(1);
            addedLogs[1].ChangeQuantity.Should().Be(-2m);
            addedLogs[1].BalanceAfterChange.Should().Be(6m);
            addedLogs[1].LogDate.Should().Be(_fixedNow);

            _inventoryLogRepoMock.Verify(r => r.AddAsync(It.IsAny<InventoryLog>()), Times.Exactly(2));
        }

        #endregion

        #region Helpers & Builders
        // إعداد Mock لمستودع أرصدة المخزون وإرجاع الأرصدة المحددة للاختبار،
        // مع تطبيق شرط البحث (Predicate) عليها لمحاكاة سلوك الاستعلام الحقيقي.
        private void SetupExistingBalances(params InventoryBalance[] balances)
        {
            _inventoryBalanceRepoMock
                .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>()))
                .ReturnsAsync((Expression<Func<InventoryBalance, bool>> predicate) =>
                    balances.Where(predicate.Compile()).ToList());
        }

        // إعداد Mock لعملية إضافة سجلات حركة المخزون،
        // والتقاط جميع السجلات المضافة داخل قائمة لاستخدامها لاحقاً في التحقق من نتائج الاختبار.
        private List<InventoryLog> CaptureAddedLogs()
        {
            var logs = new List<InventoryLog>();
            _inventoryLogRepoMock
                .Setup(r => r.AddAsync(It.IsAny<InventoryLog>()))
                .Callback<InventoryLog>(log => logs.Add(log))
                .ReturnsAsync((InventoryLog log) => log);
            return logs;
        }

        // إنشاء كيان InventoryBalance تجريبي يحتوي على رقم الفرع والمنتج والكمية المحددة.
        private static InventoryBalance CreateBalance(int locationId, int productId, decimal quantity) =>
            new()
            {
                LocationId = locationId,
                ProductId = productId,
                Quantity = quantity
            };

        // إنشاء عنصر بيع تجريبي ProcessedOrderItem بقيم افتراضية،
        // مع إمكانية تخصيص المنتج والوحدة والكمية ومعامل التحويل حسب احتياجات كل اختبار.
        private static ProcessedOrderItem CreateSoldItem(
            int productId = 10,
            int unitId = 1,
            decimal quantity = 1m,
            decimal piecesPerUnit = 1m) =>
            new(
                UnitId: unitId,
                ProductId: productId,
                PiecesPerUnit: piecesPerUnit,
                Quantity: quantity,
                UnitPrice: 500m,
                UnitCost: 350m,
                CurrencyId: 1,
                ExchangeRate: 1m,
                DiscountAmount: 0m,
                TaxClassId: 1,
                IsFreeItem: false,
                IsReturnable: true,
                PromoId: null,
                TaxTypeSnapshot: "Percentage",
                TaxValueSnapshot: 0m,
                TaxAmountYER: 0m,
                SubTotalBaseYER: 500m,
                ProfitAmountYER: 150m);

        #endregion
    }
}
