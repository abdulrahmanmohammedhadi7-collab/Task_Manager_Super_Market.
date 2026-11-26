

using Application.Common.Models;
using Application.DTOs.Promotions;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using MediatR;

namespace Application.Features.Promotions.Queries.GetPromotionsPaged
{
    public class GetPromotionsPagedQueryHandler: IRequestHandler<GetPromotionsPagedQuery, Result<PagedResult<PromotionListItemDto>>>
    {
        private readonly IPromotionRepository _promoRepo;
        private readonly IDateTimeProvider _dateTime;

        public GetPromotionsPagedQueryHandler(
            IPromotionRepository promoRepo,
            IDateTimeProvider dateTime)
        {
            _promoRepo = promoRepo;
            _dateTime = dateTime;
        }

        public async Task<Result<PagedResult<PromotionListItemDto>>> Handle(GetPromotionsPagedQuery request,CancellationToken cancellationToken)
        {
            var paged = await _promoRepo.GetPromotionsPagedAsync(
                searchTerm: request.SearchTerm,
                promoTypeId: request.PromoTypeId,
                targetId: request.TargetId,
                timeStatus: request.TimeStatus,
                isActive: request.IsActive,
                currentTime: _dateTime.Now,
                pageNumber: request.PageNumber,
                pageSize: request.PageSize,
                cancellationToken: cancellationToken);

            return Result<PagedResult<PromotionListItemDto>>.Success(paged,200,"تم جلب قائمة العروض الترويجية بنجاح.");
        }
    }
}
