using Application.Common.Models;
using Application.DTOs.Inventory;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Inventory.Queries.GetInventoryLogsPaged
{
    public class GetInventoryLogsPagedQueryHandler: IRequestHandler<GetInventoryLogsPagedQuery, Result<PagedResult<InventoryLogItemDto>>>
    {
        private readonly IInventoryRepository _repo;
        public GetInventoryLogsPagedQueryHandler(IInventoryRepository repo) => _repo = repo;

        public async Task<Result<PagedResult<InventoryLogItemDto>>> Handle(
            GetInventoryLogsPagedQuery request, CancellationToken cancellationToken)
        {
            if (request.FromDate.HasValue && request.ToDate.HasValue && request.FromDate.Value.Date > request.ToDate.Value.Date)
                return Result<PagedResult<InventoryLogItemDto>>.Failure("تاريخ البداية يجب أن يكون قبل أو يساوي تاريخ النهاية.", 400);

            var paged = await _repo.GetInventoryLogsPagedAsync(
                request.ProductId, request.UnitId, request.LocationId, request.ReasonTypeId,
                request.FromDate, request.ToDate, request.PageNumber, request.PageSize, cancellationToken);

            return Result<PagedResult<InventoryLogItemDto>>.Success(paged, 200, "تم جلب سجل حركات المخزون بنجاح.");
        }
    }
}
