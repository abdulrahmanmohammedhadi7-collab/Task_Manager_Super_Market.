using Application.Interfaces.Models;

namespace Application.Interfaces.Services
{
    public interface IPaymentMethodCacheService
    {
        // يرجع قاموس: المفتاح הוא الـ MethodID
        Task<Dictionary<int, PaymentMethodCacheItem>> GetActivePaymentMethodsAsync();
        void ClearCache();
    }
}
