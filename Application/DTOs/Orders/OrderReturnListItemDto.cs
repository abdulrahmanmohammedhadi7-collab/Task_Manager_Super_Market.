namespace Application.DTOs.Orders
{
    public record OrderReturnListItemDto(
     int ReturnId,
     string ReturnNumber,              // رقم إيصال المرتجع المطبوع (مثال: RET-0000001)
     DateTime ReturnDate,              // تاريخ ووقت المرتجع

     // بيانات الفاتورة الأصلية
     int OriginalOrderId,
     string OriginalReceiptNumber,     // رقم فاتورة البيع الأصلية (مثال: INV-0000015)

     // بيانات المكان והموظف
     string PeriodName,                // اسم הوردية التي تم فيها المرتجع
     string LocationName,              // اسم الفرع/المعرض
     string CashierUsername,           // الموظف الذي نفذ المرتجع

     // بيانات العميل (إن وجد)
     string CustomerName,

     // الحالة والمبالغ
     int RefundStatusId,
     string RefundStatusName,          // حالة الرد (نقداً، מخصوم من الدين، جزئي)
     decimal TotalRefundAmountYER,     // إجمالي قيمة المرتجع باليمني

     // إحصائية بسيطة
     int ReturnedItemsCount,           // كم عدد الأصناف المختلفة التي أرجعها في هذا الإيصال؟

     bool IsActive
 );
}
