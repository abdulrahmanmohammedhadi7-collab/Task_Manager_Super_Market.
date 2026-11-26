using Application.Common.Models;
using Application.DTOs.Inventory;
using Application.Interfaces.Models;
using MediatR;


namespace Application.Features.Inventory.Queries.GetInventoryLogsPaged
{
    public sealed record GetInventoryLogsPagedQuery(
        int? ProductId = null,
        int? UnitId = null,
        int? LocationId = null,
        int? ReasonTypeId = null,
        DateTime? FromDate = null,
        DateTime? ToDate = null,
        int PageNumber = 1,
        int PageSize = 20
    ) : IRequest<Result<PagedResult<InventoryLogItemDto>>>;
}
