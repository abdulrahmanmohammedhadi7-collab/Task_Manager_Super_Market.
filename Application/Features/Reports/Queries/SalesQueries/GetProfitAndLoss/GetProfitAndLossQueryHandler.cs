using Application.Common.Models;
using Application.DTOs.Reports.SalesReports;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Reports.Queries.SalesQueries.GetProfitAndLoss
{
    public sealed class GetProfitAndLossQueryHandler : IRequestHandler<GetProfitAndLossQuery, Result<ProfitAndLossReportDto>>
    {
        private readonly IReportsRepository _reportsRepo;

        public GetProfitAndLossQueryHandler(IReportsRepository reportsRepo) => _reportsRepo = reportsRepo;

        public async Task<Result<ProfitAndLossReportDto>> Handle(GetProfitAndLossQuery request, CancellationToken cancellationToken)
        {
            var report = await _reportsRepo.GetProfitAndLossAsync(
                request.FromDate, request.ToDate, request.LocationId, cancellationToken);

            return Result<ProfitAndLossReportDto>.Success(report);
        }
    }
}
