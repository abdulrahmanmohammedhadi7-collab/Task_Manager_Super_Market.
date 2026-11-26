namespace API.Requests.Order
{
    public sealed record OrderReturnItemRequest(
       int OrderDetailId,          // رقم السطر الأصلي في فاتورة المبيعات
       decimal QuantityReturned,   // إجمالي الكمية المرتجعة (سليمة + تالفة)
       decimal DamagedQuantity,    // الكمية التالفة منها (0 إذا كانت كلها سليمة)
       int ReasonTypeId            // سبب الإرجاع من جدول InventoryReasons
    );

    public sealed record CreateOrderReturnRequest(
         Guid IdempotencyKey,        // مفتاح منع تكرار العملية
         int PeriodId,               // الوردية الحالية للكاشير
         int OrderId,       // رقم الفاتورة الأصلية التي سيتم الإرجاع منها
         string? Notes,              // ملاحظات المرتجع
         IReadOnlyList<OrderReturnItemRequest> Items
    );
}
