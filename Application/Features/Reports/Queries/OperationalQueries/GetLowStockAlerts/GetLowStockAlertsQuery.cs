using Application.Common.Models;
using Application.DTOs.Reports.OperationalReports;
using MediatR;


namespace Application.Features.Reports.Queries.OperationalQueries.GetLowStockAlerts
{
    public sealed record GetLowStockAlertsQuery(
        int? LocationId = null,
        int? CategoryId = null,
        bool OnlyOutOfStock = false,
        int PageNumber = 1,
        int PageSize = 20
    ) : IRequest<Result<LowStockAlertsReportDto>>;
}
