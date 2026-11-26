using Application.Common.Models;
using MediatR;

namespace Application.Features.Promotions.Commands.ReactivatePromotion
{
    public sealed record ReactivatePromotionCommand(int PromoId) : IRequest<Result<bool>>;
}
