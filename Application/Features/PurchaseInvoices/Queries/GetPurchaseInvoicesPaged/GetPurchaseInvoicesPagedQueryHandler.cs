using Application.Common.Models;
using Application.DTOs.PurchaseInvoices;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using MediatR;

namespace Application.Features.PurchaseInvoices.Queries.GetPurchaseInvoicesPaged
{


    public class GetPurchaseInvoicesPagedQueryHandler: IRequestHandler<GetPurchaseInvoicesPagedQuery, Result<PagedResult<PurchaseInvoiceListItemDto>>>
    {
        private readonly IPurchaseInvoiceRepository _repo;
        public GetPurchaseInvoicesPagedQueryHandler(IPurchaseInvoiceRepository repo) => _repo = repo;

        public async Task<Result<PagedResult<PurchaseInvoiceListItemDto>>> Handle(GetPurchaseInvoicesPagedQuery request, CancellationToken cancellationToken)
        {
            if (request.FromDate.HasValue && request.ToDate.HasValue && request.FromDate.Value.Date > request.ToDate.Value.Date)
                return Result<PagedResult<PurchaseInvoiceListItemDto>>.Failure("تاريخ البداية يجب أن يكون قبل أو يساوي تاريخ النهاية.", 400);

            var paged = await _repo.GetPurchaseInvoicesPagedAsync(
                request.SearchTerm, request.SupplierId, request.LocationId, request.CurrencyId,
                request.PaymentStatusId, request.FromDate, request.ToDate, request.IsActive,
                request.PageNumber, request.PageSize, cancellationToken);

            return Result<PagedResult<PurchaseInvoiceListItemDto>>.Success(paged, 200, "تم جلب قائمة فواتير المشتريات بنجاح.");
        }
    }
}
