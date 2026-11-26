

namespace Application.DTOs.PurchaseInvoices
{
    public sealed record ProcessedPurchaseItem(
        int UnitId,
        int ProductId,
        string ProductName,
        decimal PiecesPerUnitSnapshot,
        decimal Quantity,
        decimal BonusQuantity,
        decimal TotalBasePieces,        // إجمالي الحبات الداخلة للمخزن = (الكمية + البونص) × معامل التحويل
        decimal UnitPrice,
        decimal DiscountAmount,
        decimal TaxPercentage,
        DateOnly? ExpiryDate,
        decimal TaxAmountOriginal,
        decimal SubTotalOriginal,
        decimal TaxAmountYER,
        decimal SubTotalBaseYER,
        decimal EffectiveUnitCostYER    // التكلفة الفعلية للوحدة باليمني بعد الخصم والضريبة والبونص
    );

    public sealed record PurchaseCalculationResult(
        decimal TotalDiscountOriginal,
        decimal TotalTaxOriginal,
        decimal TotalAmountOriginal,
        int PaymentStatusId,
        IReadOnlyList<ProcessedPurchaseItem> ProcessedItems
    );
}
