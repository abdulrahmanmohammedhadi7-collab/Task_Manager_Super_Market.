

namespace Domain.Constants
{
    // 2. ثوابت طرق الدفع الأساسية (تطابق جدول PaymentMethods)
    public static class PaymentMethodConsts
    {
        public const int Cash = 1;          // نقداً (كاش)
        public const int BankTransfer = 2;  // تحويل بنكي / حوالة
        public const int CreditCard = 3;    // بطاقة ائتمان / شبكة
    }
}
