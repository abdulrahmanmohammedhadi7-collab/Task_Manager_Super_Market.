using Application.Common.Models;
using Application.DTOs.Inventory;
using Application.Interfaces.Models;
using MediatR;


namespace Application.Features.Inventory.Queries.GetInventoryBalancesPaged
{
    public sealed record GetInventoryBalancesPagedQuery(
        string? SearchTerm = null,
        int? LocationId = null,
        int? CategoryId = null,
        bool OnlyLowStock = false,
        bool? OnlyInStock = null,
        int PageNumber = 1,
        int PageSize = 20
    ) : IRequest<Result<PagedResult<InventoryBalanceItemDto>>>;
}
