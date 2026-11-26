using Application.Common.Models;
using Application.DTOs.Application.Features.Orders.DTOs;


namespace Application.Interfaces.Services
{
    public interface IPromotionService
    {
        Task<Result<List<EnrichedItemDto>>> ApplyPromotionsAsync(List<EnrichedItemDto> items, Dictionary<int, decimal> activeExchangeRates);
    }
}
