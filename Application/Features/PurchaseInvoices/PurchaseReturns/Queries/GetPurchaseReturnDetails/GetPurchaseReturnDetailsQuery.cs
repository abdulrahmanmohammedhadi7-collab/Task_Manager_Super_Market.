

using Application.Common.Models;
using Application.DTOs.PurchaseInvoices;
using MediatR;

namespace Application.Features.PurchaseInvoices.PurchaseReturns.Queries.GetPurchaseReturnDetails
{
    public sealed record GetPurchaseReturnDetailsQuery(
        int? PurchaseReturnId = null,
        string? ReturnNumber = null
    ) : IRequest<Result<PurchaseReturnFullDetailsDto>>;
}
