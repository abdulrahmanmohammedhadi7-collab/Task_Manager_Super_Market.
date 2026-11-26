using Application.Common.Models;
using Application.DTOs.Inventory;
using MediatR;


namespace Application.Features.Inventory.Queries.GetInventoryValuation
{
    public sealed record GetInventoryValuationQuery(
        string? SearchTerm = null,
        int? CategoryId = null,
        bool OnlyLowStock = false,
        int PageNumber = 1,
        int PageSize = 20
    ) : IRequest<Result<InventoryValuationReportDto>>;
}
