using Application.Common.Models;
using MediatR;

namespace Application.Features.Promotions.Commands.DeactivatePromotion
{
    public sealed record DeactivatePromotionCommand(int PromoId) : IRequest<Result<bool>>;
}
