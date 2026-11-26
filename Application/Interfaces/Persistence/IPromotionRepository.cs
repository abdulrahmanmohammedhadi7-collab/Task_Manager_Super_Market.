
using Application.DTOs.Promotions;
using Application.Interfaces.Models;
using Domain.Entities;

namespace Application.Interfaces.Persistence
{
    public interface IPromotionRepository : IGenericRepository<Promotion>
    {
        Task<PagedResult<PromotionListItemDto>> GetPromotionsPagedAsync(
            string? searchTerm,
            int? promoTypeId,
            int? targetId,
            string? timeStatus,
            bool? isActive,
            DateTime currentTime,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default);

        Task<PromotionFullDetailsDto?> GetPromotionFullDetailsByIdAsync(
            int promoId,
            DateTime currentTime,
            CancellationToken cancellationToken = default);
    }
}
