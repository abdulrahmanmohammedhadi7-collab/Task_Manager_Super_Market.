using Application.DTOs;
using Application.Interfaces.Persistence;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;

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

    }
}
