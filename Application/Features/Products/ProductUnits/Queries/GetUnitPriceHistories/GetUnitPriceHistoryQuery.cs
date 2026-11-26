using Application.Common.Models;
using Application.DTOs.Products_Units;
using MediatR;


namespace Application.Features.Products.ProductUnits.Queries.GetUnitPriceHistories
{
    public sealed record GetUnitPriceHistoryQuery(int UnitId)
        : IRequest<Result<IReadOnlyList<ProductPriceHistoryItemDto>>>;
}
