using Application.Common.Models;
using Application.DTOs.Orders;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;

namespace Application.Services
{
    public class InventoryService : IInventoryService
    {

        private readonly IGenericRepository<InventoryLog> _inventoryLogRepo;
        private readonly IGenericRepository<InventoryBalance> _inventoryBalanceRepo;
        private readonly IDateTimeProvider _dateTime;
        public InventoryService(
            IGenericRepository<InventoryLog> inventoryLogRepo,
            IGenericRepository<InventoryBalance> inventoryBalanceRepo,
            IDateTimeProvider dateTime)
        {
            _inventoryLogRepo = inventoryLogRepo;
            _inventoryBalanceRepo = inventoryBalanceRepo;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> DeductStockForSaleAsync(
            int orderId, int locationId, int cashierId, List<ProcessedOrderItem> soldItems)
        {


            if (soldItems == null || !soldItems.Any())
                return Result<bool>.Failure("لا توجد أصناف لخصمها من المخزون.");

            if (soldItems.Any(i => i.Quantity <= 0 || i.PiecesPerUnit <= 0))
                return Result<bool>.Failure("خطأ بيانات: الكميات ومعامل التحويل (PiecesPerUnit) يجب أن تكون أكبر من الصفر.");

            // =========================================================
            // 🌟 1. جلب أرصدة المنتجات دفعة واحدة (Bulk Fetch - Tracked)
            // =========================================================

            // أ) نستخرج أرقام المنتجات الأساسية (ProductIds) بدون تكرار
            var distinctProductIds = soldItems.Select(x => x.ProductId).Distinct().ToList();

            // ب) نستخدم دالتك GetListTrackedAsync لأننا سنقوم بـ "تعديل" (Update) هذه الأرصدة
            // (الـ Tracking هنا ضروري لكي يكتشف EF Core التغيير في الكمية ويحفظه تلقائياً)
            var existingBalancesList = await _inventoryBalanceRepo.GetListTrackedAsync(
                predicate: b => b.LocationId == locationId && distinctProductIds.Contains(b.ProductId)
            );

            // ج) نحول القائمة إلى قاموس (Dictionary) في الرام لسرعة البحث O(1) داخل اللوب
            var balancesDict = existingBalancesList.ToDictionary(b => b.ProductId);

            // 2. تجميع إجمالي الحبات المطلوبة لكل منتج وفحص كفاية الرصيد (منع البيع بالسالب!)
            var requiredQtyPerProduct = soldItems
                .GroupBy(i => i.ProductId)
                .ToDictionary(g => g.Key, g => g.Sum(x => Math.Round(x.Quantity * x.PiecesPerUnit, 3)));

            foreach (var kvp in requiredQtyPerProduct)
            {
                balancesDict.TryGetValue(kvp.Key, out var bal);
                decimal availableQty = bal?.Quantity ?? 0m;

                if (availableQty < kvp.Value)
                {
                    return Result<bool>.Failure(
                        $"الرصيد المتاح للمنتج رقم ({kvp.Key}) في هذا الفرع هو ({availableQty} حبة) ولا يكفي لبيع ({kvp.Value} حبة)!");
                }
            }


            // توحيد الوقت لكل الحركات في هذه الفاتورة
            DateTime now = _dateTime.Now;

            // =========================================================
            // 🌟 2. خصم المخزون وتوثيق السجلات (The Core Loop)
            // =========================================================

            foreach (var item in soldItems)
            {
                decimal baseQuantityToDeduct = Math.Round(item.Quantity * item.PiecesPerUnit, 3);

                var balance = balancesDict[item.ProductId];

                balance.Quantity = Math.Round(balance.Quantity - baseQuantityToDeduct, 3);
                balance.LastModified = now;
                balance.UserModified = cashierId;

                var log = new InventoryLog
                {
                    UnitId = item.UnitId,
                    LocationId = locationId,
                    OrderId = orderId,
                    ChangeQuantity = -baseQuantityToDeduct,
                    BalanceAfterChange = balance.Quantity,
                    ReasonTypeId = InventoryReasonConsts.Sale,
                    LogDate = now,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = cashierId,
                    LastModified = now,
                    UserModified = cashierId
                };

                await _inventoryLogRepo.AddAsync(log);
            }

            return Result<bool>.Success(true);
        
        }
    }
}

