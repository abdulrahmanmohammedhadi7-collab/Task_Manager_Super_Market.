using Application.Common.Models;
using Application.DTOs.PurchaseInvoices;
using MediatR;


namespace Application.Features.PurchaseInvoices.Queries.GetPurchaseInvoiceDetails
{
    public sealed record GetPurchaseInvoiceDetailsQuery(int? InvoiceId = null, string? InvoiceNumber = null) : IRequest<Result<PurchaseInvoiceFullDetailsDto>>;
}
