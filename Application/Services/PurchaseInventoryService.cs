using Application.DTOs.PurchaseInvoices;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;

namespace Application.Services;

public class PurchaseInventoryService : IPurchaseInventoryService
{
    private readonly IGenericRepository<InventoryBalance> _inventoryBalanceRepo;
    private readonly IGenericRepository<InventoryLog> _inventoryLogRepo;
    private readonly IGenericRepository<ProductUnit> _unitRepo;
    private readonly IGenericRepository<ProductPriceHistory> _priceHistoryRepo;

    public PurchaseInventoryService(
        IGenericRepository<InventoryBalance> inventoryBalanceRepo,
        IGenericRepository<InventoryLog> inventoryLogRepo,
        IGenericRepository<ProductUnit> unitRepo,
        IGenericRepository<ProductPriceHistory> priceHistoryRepo)
    {
        _inventoryBalanceRepo = inventoryBalanceRepo;
        _inventoryLogRepo = inventoryLogRepo;
        _unitRepo = unitRepo;
        _priceHistoryRepo = priceHistoryRepo;
    }

    public async Task ApplyInventoryAndCostingAsync(
        PurchaseInvoice invoice,
        IReadOnlyList<ProcessedPurchaseItem> processedItems,
        int locationId,
        int userId,
        DateTime now)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        if (processedItems == null || processedItems.Count == 0)
            return;

        var distinctProductIds = processedItems.Select(i => i.ProductId).Distinct().ToList();

        // 1. جلب إجمالي المخزون القديم لكل منتج عبر جميع المواقع الفعالة لحساب المتوسط المرجّح (IAS 2)
        var allActiveBalances = await _inventoryBalanceRepo.GetAllAsync(
            selector: b => new { b.ProductId, b.Quantity },
            predicate: b => distinctProductIds.Contains(b.ProductId) && b.Location.IsActive);

        var oldTotalStockPerProduct = allActiveBalances
            .GroupBy(b => b.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

        // 2. جلب أرصدة المنتجات الموجودة في موقع الاستلام فقط مع التتبع لتحديثها
        var locationBalancesList = await _inventoryBalanceRepo.GetListTrackedAsync(
            b => b.LocationId == locationId && distinctProductIds.Contains(b.ProductId));

        var locationBalancesDict = locationBalancesList.ToDictionary(b => b.ProductId);

        // 3. إنشاء تفاصيل الفاتورة وتوريد المخزون وتوثيق حركات الدخول
        foreach (var item in processedItems)
        {
            invoice.PurchaseInvoiceDetails.Add(new PurchaseInvoiceDetail
            {
                UnitId = item.UnitId,
                PiecesPerUnitSnapshot = item.PiecesPerUnitSnapshot,
                Quantity = item.Quantity,
                BonusQuantity = item.BonusQuantity,
                UnitPrice = item.UnitPrice,
                DiscountAmount = item.DiscountAmount,
                ExpiryDate = item.ExpiryDate,
                TaxPercentage = item.TaxPercentage,
                TaxAmountOriginal = item.TaxAmountOriginal,
                SubTotalOriginal = item.SubTotalOriginal,
                TaxAmountYer = item.TaxAmountYER,
                SubTotalBaseYer = item.SubTotalBaseYER,
                EffectiveUnitCostYer = item.EffectiveUnitCostYER,
                IsActive = true,
                CreatedAt = now,
                CreatedBy = userId,
                LastModified = now,
                UserModified = userId
            });

            if (locationBalancesDict.TryGetValue(item.ProductId, out var locBalance))
            {
                locBalance.Quantity = Math.Round(locBalance.Quantity + item.TotalBasePieces, 3);
                locBalance.LastModified = now;
                locBalance.UserModified = userId;
            }
            else
            {
                locBalance = new InventoryBalance
                {
                    LocationId = locationId,
                    ProductId = item.ProductId,
                    Quantity = Math.Round(item.TotalBasePieces, 3),
                    CreatedAt = now,
                    CreatedBy = userId,
                    LastModified = now,
                    UserModified = userId
                };
                await _inventoryBalanceRepo.AddAsync(locBalance);
                locationBalancesDict[item.ProductId] = locBalance;
            }

            await _inventoryLogRepo.AddAsync(new InventoryLog
            {
                UnitId = item.UnitId,
                PurchaseInvoice = invoice,
                LocationId = locationId,
                ChangeQuantity = item.TotalBasePieces,
                BalanceAfterChange = locBalance.Quantity,
                ReasonTypeId = InventoryReasonConsts.Purchase,
                LogDate = now,
                IsActive = true,
                CreatedAt = now,
                CreatedBy = userId,
                LastModified = now,
                UserModified = userId
            });
        }

        // 4. جلب الوحدات الأساسية للمنتجات لحساب التكلفة الجديدة بالمتوسط المرجّح
        var baseUnits = await _unitRepo.GetAllAsync(
            selector: u => new { u.UnitId, u.ProductId, u.SalePrice },
            predicate: u => distinctProductIds.Contains(u.ProductId) && u.PiecesPerUnit == 1m && u.IsActive);

        var baseUnitIds = baseUnits.Select(u => u.UnitId).ToList();

        var currentHistories = await _priceHistoryRepo.GetListTrackedAsync(
            ph => baseUnitIds.Contains(ph.UnitId) && ph.IsCurrent && ph.IsActive == true);

        var historyByUnitDict = currentHistories.ToDictionary(ph => ph.UnitId);

        foreach (var prodGroup in processedItems.GroupBy(i => i.ProductId))
        {
            int productId = prodGroup.Key;
            var baseUnit = baseUnits.FirstOrDefault(u => u.ProductId == productId);
            if (baseUnit == null) continue;

            decimal addedPieces = prodGroup.Sum(x => x.TotalBasePieces);
            decimal addedCostYER = prodGroup.Sum(x => x.SubTotalBaseYER);
            if (addedPieces <= 0m) continue;

            oldTotalStockPerProduct.TryGetValue(productId, out decimal oldQty);
            historyByUnitDict.TryGetValue(baseUnit.UnitId, out var currentHist);
            decimal oldCost = currentHist?.EffectiveCost ?? 0m;

            decimal newBaseCost = (oldQty > 0m && oldCost > 0m)
                ? Math.Round(((oldQty * oldCost) + addedCostYER) / (oldQty + addedPieces), 4)
                : Math.Round(addedCostYER / addedPieces, 4);

            if (currentHist == null || currentHist.EffectiveCost != newBaseCost)
            {
                decimal preservedSalePrice = currentHist?.EffectivePrice ?? baseUnit.SalePrice;

                DateTime effectiveChangeDate = currentHist != null && now < currentHist.ChangeDate
                    ? currentHist.ChangeDate
                    : now;

                if (currentHist != null)
                {
                    currentHist.IsCurrent = false;
                    currentHist.EndDate = effectiveChangeDate;
                    currentHist.LastModified = now;
                    currentHist.UserModified = userId;
                }

                await _priceHistoryRepo.AddAsync(new ProductPriceHistory
                {
                    UnitId = baseUnit.UnitId,
                    EffectivePrice = preservedSalePrice,
                    EffectiveCost = newBaseCost,
                    ChangeDate = effectiveChangeDate,
                    EndDate = null,
                    IsCurrent = true,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = userId,
                    LastModified = now,
                    UserModified = userId
                });
            }
        }
    }

    public async Task AdjustCostOnReversalAsync(
        IReadOnlyDictionary<int, (decimal BasePieces, decimal ValueYER)> productChanges,
        bool isAddingBack,
        int userId,
        DateTime now)
    {
        if (productChanges == null || productChanges.Count == 0)
            return;

        var productIds = productChanges.Keys.ToList();

        // 1. جلب إجمالي المخزون القديم عبر جميع المواقع الفعالة (قبل اعتماد حركة العكس في SQL)
        var allActiveBalances = await _inventoryBalanceRepo.GetAllAsync(
            selector: b => new { b.ProductId, b.Quantity },
            predicate: b => productIds.Contains(b.ProductId) && b.Location.IsActive);

        var oldTotalStockDict = allActiveBalances
            .GroupBy(b => b.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

        // 2. جلب الوحدات الأساسية وسجلات التكلفة الحالية
        var baseUnits = await _unitRepo.GetAllAsync(
            selector: u => new { u.UnitId, u.ProductId, u.SalePrice },
            predicate: u => productIds.Contains(u.ProductId) && u.PiecesPerUnit == 1m && u.IsActive);

        var baseUnitIds = baseUnits.Select(u => u.UnitId).ToList();
        var currentHistories = await _priceHistoryRepo.GetListTrackedAsync(
            ph => baseUnitIds.Contains(ph.UnitId) && ph.IsCurrent && ph.IsActive == true);
        var historyByUnitDict = currentHistories.ToDictionary(ph => ph.UnitId);

        foreach (var kvp in productChanges)
        {
            int productId = kvp.Key;
            decimal deltaPieces = kvp.Value.BasePieces;
            decimal deltaValueYER = kvp.Value.ValueYER;
            if (deltaPieces <= 0m) continue;

            var baseUnit = baseUnits.FirstOrDefault(u => u.ProductId == productId);
            if (baseUnit == null) continue;

            oldTotalStockDict.TryGetValue(productId, out decimal oldQty);
            historyByUnitDict.TryGetValue(baseUnit.UnitId, out var currentHist);
            decimal oldCost = currentHist?.EffectiveCost ?? 0m;

            decimal newBaseCost;
            if (isAddingBack)
            {
                // حالة إلغاء مرتجع مشتريات: نُعيد الكمية والقيمة إلى المتوسط المرجّح
                decimal totalQtyAfter = Math.Round(oldQty + deltaPieces, 3);
                if (totalQtyAfter <= 0m) continue;

                newBaseCost = (oldQty > 0m && oldCost > 0m)
                    ? Math.Round(((oldQty * oldCost) + deltaValueYER) / totalQtyAfter, 4)
                    : Math.Round(deltaValueYER / deltaPieces, 4);
            }
            else
            {
                // حالة إلغاء شراء أو إنشاء مرتجع مشتريات: نطرح الكمية والقيمة بالمعادلة العكسية
                decimal remainingQty = Math.Round(oldQty - deltaPieces, 3);
                if (remainingQty <= 0m || oldCost <= 0m) continue;

                decimal remainingValue = (oldQty * oldCost) - deltaValueYER;
                if (remainingValue <= 0m) continue;

                newBaseCost = Math.Round(remainingValue / remainingQty, 4);
            }

            if (currentHist == null || currentHist.EffectiveCost != newBaseCost)
            {
                decimal preservedSalePrice = currentHist?.EffectivePrice ?? baseUnit.SalePrice;
                DateTime effectiveDate = currentHist != null && now < currentHist.ChangeDate
                    ? currentHist.ChangeDate
                    : now;

                if (currentHist != null)
                {
                    currentHist.IsCurrent = false;
                    currentHist.EndDate = effectiveDate;
                    currentHist.LastModified = now;
                    currentHist.UserModified = userId;
                }

                await _priceHistoryRepo.AddAsync(new ProductPriceHistory
                {
                    UnitId = baseUnit.UnitId,
                    EffectivePrice = preservedSalePrice,
                    EffectiveCost = newBaseCost,
                    ChangeDate = effectiveDate,
                    EndDate = null,
                    IsCurrent = true,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = userId,
                    LastModified = now,
                    UserModified = userId
                });
            }
        }
    }
}