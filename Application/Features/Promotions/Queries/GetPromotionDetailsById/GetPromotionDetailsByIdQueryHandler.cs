

using Application.Common.Models;
using Application.DTOs.Promotions;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using MediatR;

namespace Application.Features.Promotions.Queries.GetPromotionDetailsById
{
    public class GetPromotionDetailsByIdQueryHandler: IRequestHandler<GetPromotionDetailsByIdQuery, Result<PromotionFullDetailsDto>>
    {
        private readonly IPromotionRepository _promoRepo;
        private readonly IDateTimeProvider _dateTime;

        public GetPromotionDetailsByIdQueryHandler(
            IPromotionRepository promoRepo,
            IDateTimeProvider dateTime)
        {
            _promoRepo = promoRepo;
            _dateTime = dateTime;
        }

        public async Task<Result<PromotionFullDetailsDto>> Handle(GetPromotionDetailsByIdQuery request, CancellationToken cancellationToken)
        {
            if (request.PromoId <= 0)
                return Result<PromotionFullDetailsDto>.Failure("رقم العرض الترويجي غير صالح.", 400);

            var details = await _promoRepo.GetPromotionFullDetailsByIdAsync(
                request.PromoId,
                _dateTime.Now,
                cancellationToken);

            if (details == null)
                return Result<PromotionFullDetailsDto>.Failure("العرض الترويجي المطلوب غير موجود.", 404);

            return Result<PromotionFullDetailsDto>.Success(details,200,"تم جلب تفاصيل العرض الترويجي بنجاح.");
        }
    }
}
