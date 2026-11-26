using Application.Common.Models;
using Application.DTOs.Inventory;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Inventory.Queries.GetInventoryBalancesPaged
{
    public class GetInventoryBalancesPagedQueryHandler: IRequestHandler<GetInventoryBalancesPagedQuery, Result<PagedResult<InventoryBalanceItemDto>>>
    {
        private readonly IInventoryRepository _repo;
        public GetInventoryBalancesPagedQueryHandler(IInventoryRepository repo) => _repo = repo;

        public async Task<Result<PagedResult<InventoryBalanceItemDto>>> Handle(
            GetInventoryBalancesPagedQuery request, CancellationToken cancellationToken)
        {
            var paged = await _repo.GetInventoryBalancesPagedAsync(
                request.SearchTerm, request.LocationId, request.CategoryId,
                request.OnlyLowStock, request.OnlyInStock,
                request.PageNumber, request.PageSize, cancellationToken);

            return Result<PagedResult<InventoryBalanceItemDto>>.Success(paged, 200, "تم جلب أرصدة المخزون بنجاح.");
        }
    }
}
