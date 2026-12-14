

namespace Application.Interfaces.Models
{
    public static class MoneyCalculator
    {
        // أصغر فئة عملة ورقية متداولة في السوق (100 ريال يمني)
        public const decimal SmallestCurrencyUnitYER = 100m;

        /// <summary>
        /// 1. التقريب العشري الموحد (لخانتين عشريتين) لجميع الحسابات والضرائب والتحويلات
        /// </summary>
        public static decimal RoundDecimal(decimal value)
        {
            return Math.Round(value, 2, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// 2. الجبر المحاسبي الآلي لأقرب 100 ريال يمني (يُرجع المبلغ بعد الجبر، وفارق التقريب)
        /// </summary>
        public static (decimal RoundedAmountYER, decimal RoundingDifferenceYER) RoundToNearestDenomination(decimal totalAmountYER)
        {
            if (totalAmountYER <= 0)
                return (0m, 0m);

            decimal rounded = Math.Round(totalAmountYER / SmallestCurrencyUnitYER, MidpointRounding.AwayFromZero) * SmallestCurrencyUnitYER;

            // حماية الفواتير الصغيرة (أقل من 100 ريال) من أن تتحول إلى 0 مجاناً
            if (rounded == 0)
            {
                rounded = SmallestCurrencyUnitYER;
            }

            decimal difference = rounded - totalAmountYER;
            return (rounded, difference);
        }
    }
}
