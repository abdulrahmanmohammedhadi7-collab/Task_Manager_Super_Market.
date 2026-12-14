using Application.Interfaces.Services;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System.Globalization;

namespace Inferastructure.Services
{
    public class SettingsCacheService : ISettingsCacheService
    {
        private const string CacheKey = "ActiveSystemSettings_Cache";
        private static readonly SemaphoreSlim _cacheLock = new(1, 1);
        private readonly AppDbContext _dbContext;
        private readonly IMemoryCache _cache;

        public SettingsCacheService(AppDbContext dbContext, IMemoryCache cache)
        {
            _dbContext = dbContext;
            _cache = cache;
        }

        public async Task<IReadOnlyDictionary<string, string>> GetAllActiveAsync(CancellationToken cancellationToken = default)
        {
            if (_cache.TryGetValue(CacheKey, out Dictionary<string, string>? cached) && cached != null)
                return cached;

            await _cacheLock.WaitAsync(cancellationToken);
            try
            {
                if (_cache.TryGetValue(CacheKey, out cached) && cached != null)
                    return cached;

                var settingsDict = await _dbContext.Settings
                    .AsNoTracking()
                    .Where(s => s.IsActive)
                    .ToDictionaryAsync(s => s.SettingKey, s => s.SettingValue, StringComparer.OrdinalIgnoreCase, cancellationToken);

                _cache.Set(CacheKey, settingsDict, TimeSpan.FromHours(12));
                return settingsDict;
            }
            finally
            {
                _cacheLock.Release();
            }
        }

        public async Task<string> GetStringAsync(string key, string defaultValue = "", CancellationToken cancellationToken = default)
        {
            var all = await GetAllActiveAsync(cancellationToken);
            return all.TryGetValue(key, out var val) ? val : defaultValue;
        }

        public async Task<int> GetIntAsync(string key, int defaultValue = 0, CancellationToken cancellationToken = default)
        {
            var all = await GetAllActiveAsync(cancellationToken);
            return all.TryGetValue(key, out var val) && int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result)
                ? result
                : defaultValue;
        }

        public async Task<decimal> GetDecimalAsync(string key, decimal defaultValue = 0m, CancellationToken cancellationToken = default)
        {
            var all = await GetAllActiveAsync(cancellationToken);
            return all.TryGetValue(key, out var val) && decimal.TryParse(val, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal result)
                ? result
                : defaultValue;
        }

        public async Task<bool> GetBoolAsync(string key, bool defaultValue = false, CancellationToken cancellationToken = default)
        {
            var all = await GetAllActiveAsync(cancellationToken);
            return all.TryGetValue(key, out var val) && bool.TryParse(val, out bool result)
                ? result
                : defaultValue;
        }

        public void ClearCache()
        {
            _cache.Remove(CacheKey);
        }
    }
}
