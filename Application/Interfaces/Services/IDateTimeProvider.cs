namespace Application.Interfaces.Services
{
    public interface IDateTimeProvider
    {
        /// <summary>
        /// الوقت والتاريخ الحالي بتوقيت اليمن الموحّد (UTC+3)
        /// </summary>
        DateTime Now { get; }

        /// <summary>
        /// بداية اليوم الحالي الساعة 00:00:00 بتوقيت اليمن (مفيد لتقارير اليوم وانتهاء الكاش)
        /// </summary>
        DateTime Today { get; }

        /// <summary>
        /// التوقيت العالمي UTC (للاستخدامات القياسية فقط مثل توكن JWT)
        /// </summary>
        DateTime UtcNow { get; }
    }
}
