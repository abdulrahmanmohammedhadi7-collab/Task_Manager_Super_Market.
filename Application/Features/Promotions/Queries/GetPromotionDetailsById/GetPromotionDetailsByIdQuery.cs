using Application.Common.Models;
using Application.DTOs.Promotions;
using MediatR;

namespace Application.Features.Promotions.Queries.GetPromotionDetailsById
{
    public sealed record GetPromotionDetailsByIdQuery(int PromoId) : IRequest<Result<PromotionFullDetailsDto>>;
}
