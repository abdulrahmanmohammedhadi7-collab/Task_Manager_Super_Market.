using Application.Common.Models;
using Application.DTOs.Reports.SalesReports;
using MediatR;


namespace Application.Features.Reports.Queries.SalesQueries.GetSalesSummary
{

    public sealed record GetSalesSummaryQuery(
        DateTime FromDate,
        DateTime ToDate,
        string GroupBy = "Day",
        int? LocationId = null,
        int? CashierUserId = null
    ) : IRequest<Result<SalesSummaryReportDto>>;
}
