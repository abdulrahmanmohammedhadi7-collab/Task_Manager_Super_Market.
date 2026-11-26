using Application.Common.Models;
using MediatR;

namespace Application.Features.Promotions.Commands.UpdatePromotion
{
    public sealed record UpdatePromotionCommand(
        int PromoId,
        string PromoName,
        DateTime StartDate,
        DateTime EndDate,
        int Priority
    ) : IRequest<Result<bool>>;
}
