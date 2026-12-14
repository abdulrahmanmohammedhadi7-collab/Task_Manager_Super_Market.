using Application.Common.Models;
using Application.DTOs.Reports.OperationalReports;
using MediatR;


namespace Application.Features.Reports.Queries.OperationalQueries.GetExpiryAlerts
{
    public sealed record GetExpiryAlertsQuery(
    int DaysAhead = 30,
    int? LocationId = null,
    bool OnlyInStock = true,
    int PageNumber = 1,
    int PageSize = 20
) : IRequest<Result<ExpiryAlertsReportDto>>;
}
