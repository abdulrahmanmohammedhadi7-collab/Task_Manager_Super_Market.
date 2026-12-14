using Application.Common.Models;
using Application.DTOs.Reports.SalesReports;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Reports.Queries.SalesQueries.GetSalesSummary
{

    public sealed class GetSalesSummaryQueryHandler : IRequestHandler<GetSalesSummaryQuery, Result<SalesSummaryReportDto>>
    {
        private readonly IReportsRepository _reportsRepo;

        public GetSalesSummaryQueryHandler(IReportsRepository reportsRepo)
        {
            _reportsRepo = reportsRepo;
        }

        public async Task<Result<SalesSummaryReportDto>> Handle(GetSalesSummaryQuery request, CancellationToken cancellationToken)
        {
            var report = await _reportsRepo.GetSalesSummaryAsync(
                request.FromDate,
                request.ToDate,
                request.GroupBy,
                request.LocationId,
                request.CashierUserId,
                cancellationToken);

            return Result<SalesSummaryReportDto>.Success(report);
        }
    }
}
