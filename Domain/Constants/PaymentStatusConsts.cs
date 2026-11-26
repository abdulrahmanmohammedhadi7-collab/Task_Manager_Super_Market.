

namespace Domain.Constants
{
    // 1. ثوابت حالات الدفع (تطابق جدول PaymentStatuses)
    public static class PaymentStatusConsts
    {
        public const int Paid = 1;          // مدفوعة بالكامل
        public const int Credit = 2;        // آجلة (دين كامل)
        public const int Partial = 3;       // مسددة جزئياً
    }
}
