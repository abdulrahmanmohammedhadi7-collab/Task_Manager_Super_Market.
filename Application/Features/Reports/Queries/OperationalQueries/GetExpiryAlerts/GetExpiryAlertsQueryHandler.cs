using Application.Common.Models;
using Application.DTOs.Reports.OperationalReports;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Reports.Queries.OperationalQueries.GetExpiryAlerts
{

    public sealed class GetExpiryAlertsQueryHandler : IRequestHandler<GetExpiryAlertsQuery, Result<ExpiryAlertsReportDto>>
    {
        private readonly IReportsRepository _repo;
        public GetExpiryAlertsQueryHandler(IReportsRepository repo) => _repo = repo;

        public async Task<Result<ExpiryAlertsReportDto>> Handle(GetExpiryAlertsQuery request, CancellationToken cancellationToken)
        {
            var report = await _repo.GetExpiryAlertsAsync(
                request.DaysAhead, request.LocationId, request.OnlyInStock, request.PageNumber, request.PageSize, cancellationToken);
            return Result<ExpiryAlertsReportDto>.Success(report);
        }
    }
}
