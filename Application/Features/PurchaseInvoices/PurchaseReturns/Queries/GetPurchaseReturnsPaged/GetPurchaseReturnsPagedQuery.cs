

using Application.Common.Models;
using Application.DTOs.PurchaseInvoices;
using Application.Interfaces.Models;
using MediatR;

namespace Application.Features.PurchaseInvoices.PurchaseReturns.Queries.GetPurchaseReturnsPaged
{
    public sealed record GetPurchaseReturnsPagedQuery(
        string? SearchTerm = null,
        int? PurchaseInvoiceId = null,
        int? SupplierId = null,
        int? LocationId = null,
        DateTime? FromDate = null,
        DateTime? ToDate = null,
        bool? IsActive = true,
        int PageNumber = 1,
        int PageSize = 20
    ) : IRequest<Result<PagedResult<PurchaseReturnListItemDto>>>;
}
