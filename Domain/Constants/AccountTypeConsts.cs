

namespace Domain.Constants
{
    // 3. ثوابت أنواع الحسابات المالية (تطابق جدول AccountTypes)
    public static class AccountTypeConsts
    {
        public const int Cash = 1;          // صندوق نقدي
        public const int Bank = 2;          // حساب بنكي
        public const int Credit = 3;        // حساب شبكة / ائتمان
        public const int Investment = 4;    // حساب استثماري
    }
}
