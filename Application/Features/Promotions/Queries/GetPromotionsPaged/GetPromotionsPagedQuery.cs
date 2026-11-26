using Application.Common.Models;
using Application.DTOs.Promotions;
using Application.Interfaces.Models;
using MediatR;

namespace Application.Features.Promotions.Queries.GetPromotionsPaged
{

    public sealed record GetPromotionsPagedQuery(
        string? SearchTerm = null,
        int? PromoTypeId = null,
        int? TargetId = null,
        string? TimeStatus = null, // ACTIVE_NOW | UPCOMING | EXPIRED
        bool? IsActive = null,
        int PageNumber = 1,
        int PageSize = 20
    ) : IRequest<Result<PagedResult<PromotionListItemDto>>>;
}
