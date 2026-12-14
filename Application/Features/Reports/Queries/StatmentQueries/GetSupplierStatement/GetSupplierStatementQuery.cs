using Application.Common.Models;
using Application.DTOs.Reports.StatementsReport;
using MediatR;

namespace Application.Features.Reports.Queries.StatmentQueries.GetSupplierStatement
{
    public sealed record GetSupplierStatementQuery(
        int SupplierId,
        DateTime FromDate,
        DateTime ToDate,
        int? CurrencyId = null
    ) : IRequest<Result<SupplierStatementReportDto>>;
}
