using Application.DTOs;
using Domain.Entities;

namespace Application.Interfaces.Persistence
{
    public interface IExchangeRateRepository : IGenericRepository<ExchangeRate>
    {
        Task AddNewExchangeRateAsync(int currencyId, decimal newRate, int userId);
   
    }
}
