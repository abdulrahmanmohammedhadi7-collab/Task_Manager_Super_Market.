using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Inferastructure.Repositories
{
    public class ExchangeRateRepository : GenericRepository<ExchangeRate>, IExchangeRateRepository
    {
        public ExchangeRateRepository(AppDbContext dbContext) : base(dbContext)
        {
        }

        public async Task AddNewExchangeRateAsync(int currencyId, decimal newRate, int userId)
        {
            await _dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"EXEC AddNewExchangeRate @CurrencyID={currencyId}, @NewRate={newRate}, @UserID={userId}");
        }

        public async Task<IReadOnlyList<CurrentExchangeRateDto>> GetCurrentRatesDtoAsync()
        {
            return await _dbContext.ExchangeRates
                .AsNoTracking()
                .Where(e => e.IsCurrent == true && e.IsActive == true && e.Currency.IsActive == true)
                .Select(e => new CurrentExchangeRateDto
                {
                    RateId = e.RateId,
                    CurrencyCode = e.Currency.CurrencyCode,
                    CurrencyName = e.Currency.CurrencyName,
                    RateToLocal = e.RateToLocal,
                    EffectiveDate = e.EffectiveDate
                })
                .ToListAsync();
        }

        public async Task<IReadOnlyList<ExchangeRateHistoryDto>> GetRateHistoryDtoAsync(int currencyId)
        {
            return await _dbContext.ExchangeRates
                .AsNoTracking()
                .Where(e => e.CurrencyId == currencyId && e.IsActive == true)
                .OrderByDescending(e => e.EffectiveDate)
                .Select(e => new ExchangeRateHistoryDto
                {
                    RateId = e.RateId,
                    CurrencyId = e.CurrencyId,
                    CurrencyCode = e.Currency.CurrencyCode,
                    CurrencyName = e.Currency.CurrencyName,
                    RateToLocal = e.RateToLocal,
                    EffectiveDate = e.EffectiveDate,
                    IsCurrent = e.IsCurrent,
                    CreatedByUsername = e.CreatedByNavigation.Username
                })
                .ToListAsync();
        }
    }
}
