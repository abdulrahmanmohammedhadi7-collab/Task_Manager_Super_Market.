using Application.Common.Models;

namespace Application.Interfaces.Services;

public interface ITaxCacheService
{
    /// <summary>
    /// يجلب قاموساً بنسب وأنواع الضرائب הפعالة حالياً.
    /// المفتاح: رقم פئة الضريبة (TaxClassID)
    /// القيمة: كائن يحتوي עלى הנسبة والنوع (TaxCacheItem)
    /// </summary>
    Task<Dictionary<int, TaxCacheItem>> GetActiveTaxesAsync();
    void ClearCache();
}