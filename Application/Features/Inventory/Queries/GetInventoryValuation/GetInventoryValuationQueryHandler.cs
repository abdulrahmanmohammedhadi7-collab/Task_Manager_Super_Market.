using Application.Common.Models;
using Application.DTOs.Inventory;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Inventory.Queries.GetInventoryValuation
{
    public class GetInventoryValuationQueryHandler: IRequestHandler<GetInventoryValuationQuery, Result<InventoryValuationReportDto>>
    {
        private readonly IInventoryRepository _repo;
        public GetInventoryValuationQueryHandler(IInventoryRepository repo) => _repo = repo;

        public async Task<Result<InventoryValuationReportDto>> Handle(
            GetInventoryValuationQuery request, CancellationToken cancellationToken)
        {
            var report = await _repo.GetInventoryValuationPagedAsync(
                request.SearchTerm, request.CategoryId, request.OnlyLowStock,
                request.PageNumber, request.PageSize, cancellationToken);

            return Result<InventoryValuationReportDto>.Success(report, 200, "تم جلب تقرير تقييم المخزون بنجاح.");
        }
    }
}
