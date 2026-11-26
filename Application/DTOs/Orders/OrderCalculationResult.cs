namespace Application.DTOs.Orders
{

    // هذا يمثل السطر الواحد بعد أن حسبه السيرفر وأخذ لقطة الضريبة
    public record ProcessedOrderItem(
        int UnitId,
        int ProductId,         // 👈 🌟 أضفنا رقم المنتج الأساسي 🌟
        decimal PiecesPerUnit,
        decimal Quantity,
        decimal UnitPrice,       // السعر الموثوق من الداتا بيز
        decimal UnitCost,       // سعر التكلفة للوحدة
        int CurrencyId,          // عملة الصنف
        decimal ExchangeRate,    // سعر الصرف وقت البيع
        decimal DiscountAmount,  // الخصم الترويجي)
        int TaxClassId,
        bool IsFreeItem,
        bool IsReturnable,
        int? PromoId,
        string TaxTypeSnapshot,  // لقطة نوع الضريبة (نسبة أم ثابت)
        decimal TaxValueSnapshot,// لقطة قيمة الضريبة (مثلاً 15)
        decimal TaxAmountYER,    // الضريبة باليمني
        decimal SubTotalBaseYER,  // الإجمالي الشامل للسطر باليمني
        decimal ProfitAmountYER  // قيمة الربح
    );

    // هذا يمثل إجمالي الفاتورة بعد الحساب
    public record OrderCalculationResult(
        decimal TotalAmountYER,         // الصافي المطلوب من العميل
        decimal TotalTaxAmountYER,      // إجمالي ضريبة الفاتورة
        decimal TotalDiscountAmountYER, // إجمالي الخصومات
        decimal TotalCostYER,          //اجمالي التكلفة
        List<ProcessedOrderItem> ProcessedItems // السلة الموثوقة الجاهزة للحفظ
    );
}
