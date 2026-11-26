namespace Application.DTOs.Orders
{
    // 1. تفاصيل كل صنف داخل إيصال المرتجع
    public record OrderReturnItemDetailsDto(
        int ReturnItemId,
        int OrderDetailId,
        int UnitId,
        string UnitName,
        string Barcode,
        int ProductId,
        string ProductName,
        decimal PiecesPerUnitSnapshot,  // معامل التحويل التاريخي المحفوظ في الفاتورة الأصلية
        decimal QuantityReturned,       // إجمالي الكمية المرتجعة
        decimal DamagedQuantity,        // الكمية التالفة منها
        decimal GoodQuantityRestocked,  // الكمية السليمة التي عادت لرف المعرض (QuantityReturned - DamagedQuantity)
        int ReasonTypeId,
        string ReasonCode,
        string? ReasonDescription,
        decimal ReturnPriceYER,         // سعر استرداد الوحدة باليمني
        decimal SubTotalRefundYER       // إجمالي استرداد السطر باليمني
    );

    // 2. تفاصيل حركة الصرف النقدي المرتبطة بالمرتجع (إن وُجدت)
    public record OrderReturnCashRefundDto(
        int TransactionId,
        string MethodName,
        string AccountName,
        string CurrencyCode,
        decimal AmountYER,
        DateTime TransactionDate,
        string? ReferenceNumber
    );

    // 3. الكائن الكامل لتفاصيل إيصال المرتجع
    public record OrderReturnFullDetailsDto(
        int ReturnId,
        string ReturnNumber,            // رقم إيصال المرتجع (RET-0000001)
        DateTime ReturnDate,

        // بيانات الفاتورة الأصلية
        int OriginalOrderId,
        string OriginalReceiptNumber,
        DateTime OriginalOrderDate,

        // بيانات الوردية، المعرض، والكاشير
        int PeriodId,
        string PeriodName,
        int LocationId,
        string LocationName,
        int CashierUserId,
        string CashierUsername,

        // بيانات العميل
        int? CustomerId,
        string CustomerName,
        string? CustomerPhone,

        // الملخص المالي للمرتجع
        int RefundStatusId,
        string RefundStatusName,
        decimal TotalRefundAmountYER,        // إجمالي قيمة المرتجع
        decimal CashRefundedFromDrawerYER,   // المبلغ الذي خرج فعلياً من الصندوق نقداً
        decimal DeductedFromDebtYER,         // المبلغ الذي خُصم من دين الفاتورة الأصلية

        string? Notes,
        bool IsActive,

        // القوائم التفصيلية
        IReadOnlyList<OrderReturnItemDetailsDto> Items,
        IReadOnlyList<OrderReturnCashRefundDto> CashRefunds
    );
}
