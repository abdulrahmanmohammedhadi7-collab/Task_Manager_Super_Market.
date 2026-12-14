using Application.Common.Models;
using Application.DTOs.Reports.SalesReports;
using MediatR;


namespace Application.Features.Reports.Queries.SalesQueries.GetProfitAndLoss
{
    public sealed record GetProfitAndLossQuery(
        DateTime FromDate,
        DateTime ToDate,
        int? LocationId = null
    ) : IRequest<Result<ProfitAndLossReportDto>>;
}
