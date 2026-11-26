using Application.Common.Models;
using Application.DTOs.Products_Units;
using MediatR;


namespace Application.Features.Products.Queries.GetQuickItems
{
    public sealed record GetQuickItemsQuery() : IRequest<Result<IReadOnlyList<QuickItemDto>>>;
}
