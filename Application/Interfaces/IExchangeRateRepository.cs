using Application.DTOs;
using Domain.Entities;

namespace Application.Interfaces
{
    public interface IExchangeRateRepository : IGenericRepository<ExchangeRate>
    {
        Task AddNewExchangeRateAsync(int currencyId, decimal newRate, int userId);
   
    }
}
