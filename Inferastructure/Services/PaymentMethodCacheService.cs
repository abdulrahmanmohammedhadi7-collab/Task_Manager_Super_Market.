using Application.Interfaces.Models;
using Application.Interfaces.Services;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Inferastructure.Services
{
    public class PaymentMethodCacheService : IPaymentMethodCacheService
    {
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;
        private const string CACHE_KEY = "ActivePaymentMethods";

        public PaymentMethodCacheService(AppDbContext context, IMemoryCache cache)
        {
            _context = context;
            _cache = cache;
        }

        public async Task<Dictionary<int, PaymentMethodCacheItem>> GetActivePaymentMethodsAsync()
        {
            if (!_cache.TryGetValue(CACHE_KEY, out Dictionary<int, PaymentMethodCacheItem>? methods) || methods == null)
            {
                methods = await _context.PaymentMethods
                    .AsNoTracking()
                    .Where(p => p.IsActive == true)
                    .ToDictionaryAsync(
                        p => p.MethodId,
                        p => new PaymentMethodCacheItem(p.RequiresReference, p.MethodName)
                    );

                _cache.Set(CACHE_KEY, methods, TimeSpan.FromDays(1)); // ثابتة جداً (تتجدد يومياً)
            }
            return methods;
        }

        public void ClearCache() => _cache.Remove(CACHE_KEY);
    }
}
