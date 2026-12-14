using Application.Common.Models;
using Application.DTOs.Reports.OperationalReports;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Reports.Queries.OperationalQueries.GetLowStockAlerts
{

    public sealed class GetLowStockAlertsQueryHandler : IRequestHandler<GetLowStockAlertsQuery, Result<LowStockAlertsReportDto>>
    {
        private readonly IReportsRepository _repo;
        public GetLowStockAlertsQueryHandler(IReportsRepository repo) => _repo = repo;

        public async Task<Result<LowStockAlertsReportDto>> Handle(GetLowStockAlertsQuery request, CancellationToken cancellationToken)
        {
            var report = await _repo.GetLowStockAlertsAsync(
                request.LocationId, request.CategoryId, request.OnlyOutOfStock, request.PageNumber, request.PageSize, cancellationToken);
            return Result<LowStockAlertsReportDto>.Success(report);
        }
    }
}
