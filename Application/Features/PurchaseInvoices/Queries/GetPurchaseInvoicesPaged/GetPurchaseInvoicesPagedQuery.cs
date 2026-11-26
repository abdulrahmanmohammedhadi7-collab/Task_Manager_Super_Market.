using Application.Common.Models;
using Application.DTOs.PurchaseInvoices;
using Application.Interfaces.Models;
using MediatR;

namespace Application.Features.PurchaseInvoices.Queries.GetPurchaseInvoicesPaged
{
    public sealed record GetPurchaseInvoicesPagedQuery(
        string? SearchTerm = null,
        int? SupplierId = null,
        int? LocationId = null,
        int? CurrencyId = null,
        int? PaymentStatusId = null,
        DateTime? FromDate = null,
        DateTime? ToDate = null,
        bool? IsActive = true,
        int PageNumber = 1,
        int PageSize = 20
    ) : IRequest<Result<PagedResult<PurchaseInvoiceListItemDto>>>;
}
