namespace Application.Interfaces.Services;

public interface IExchangeRateCacheService
{
    /// <summary>
    /// يجلب قاموساً بأسعار הצرف الفعالة حالياً.
    /// المفتاح: رقم العملة (CurrencyID)
    /// القيمة: سعر الصرف مقابل العملة المحلية (RateToLocal)
    /// </summary>
    Task<Dictionary<int, decimal>> GetActiveRatesAsync();
    void ClearCache();
}