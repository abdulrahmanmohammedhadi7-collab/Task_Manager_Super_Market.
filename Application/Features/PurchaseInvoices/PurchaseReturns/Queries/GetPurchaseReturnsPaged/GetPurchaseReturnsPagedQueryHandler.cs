

using Application.Common.Models;
using Application.DTOs.PurchaseInvoices;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using MediatR;

namespace Application.Features.PurchaseInvoices.PurchaseReturns.Queries.GetPurchaseReturnsPaged
{
    public class GetPurchaseReturnsPagedQueryHandler
        : IRequestHandler<GetPurchaseReturnsPagedQuery, Result<PagedResult<PurchaseReturnListItemDto>>>
    {
        private readonly IPurchaseInvoiceRepository _repo;
        public GetPurchaseReturnsPagedQueryHandler(IPurchaseInvoiceRepository repo) => _repo = repo;

        public async Task<Result<PagedResult<PurchaseReturnListItemDto>>> Handle(
            GetPurchaseReturnsPagedQuery request, CancellationToken cancellationToken)
        {
            if (request.FromDate.HasValue && request.ToDate.HasValue && request.FromDate.Value.Date > request.ToDate.Value.Date)
                return Result<PagedResult<PurchaseReturnListItemDto>>.Failure("تاريخ البداية يجب أن يكون قبل أو يساوي تاريخ النهاية.", 400);

            var paged = await _repo.GetPurchaseReturnsPagedAsync(
                request.SearchTerm, request.PurchaseInvoiceId, request.SupplierId, request.LocationId,
                request.FromDate, request.ToDate, request.IsActive,
                request.PageNumber, request.PageSize, cancellationToken);

            return Result<PagedResult<PurchaseReturnListItemDto>>.Success(paged, 200, "تم جلب قائمة مرتجعات المشتريات بنجاح.");
        }
    }
}
