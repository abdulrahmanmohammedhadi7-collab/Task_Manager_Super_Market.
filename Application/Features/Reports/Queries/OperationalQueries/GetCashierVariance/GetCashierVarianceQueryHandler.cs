using Application.Common.Models;
using Application.DTOs.Reports.OperationalReports;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Reports.Queries.OperationalQueries.GetCashierVariance
{

    public sealed class GetCashierVarianceQueryHandler : IRequestHandler<GetCashierVarianceQuery, Result<CashierVarianceReportDto>>
    {
        private readonly IReportsRepository _repo;
        public GetCashierVarianceQueryHandler(IReportsRepository repo) => _repo = repo;

        public async Task<Result<CashierVarianceReportDto>> Handle(GetCashierVarianceQuery request, CancellationToken cancellationToken)
        {
            var report = await _repo.GetCashierVarianceAsync(
                request.FromDate, request.ToDate, request.LocationId, request.CashierUserId, request.OnlyWithVariance, cancellationToken);
            return Result<CashierVarianceReportDto>.Success(report);
        }
    }
}
