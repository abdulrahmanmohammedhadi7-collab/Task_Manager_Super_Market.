using Application.Common.Models;
using Application.DTOs.Suppliers;
using MediatR;


namespace Application.Features.Suppliers.Queries.GetSupplierUnpaidInvoices
{
    public sealed record GetSupplierUnpaidInvoicesQuery(
    int SupplierId,
    int? CurrencyId = null
) : IRequest<Result<SupplierUnpaidSummaryDto>>;
}
