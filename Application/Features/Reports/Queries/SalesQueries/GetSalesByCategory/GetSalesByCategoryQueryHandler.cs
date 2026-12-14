using Application.Common.Models;
using Application.DTOs.Reports.SalesReports;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Reports.Queries.SalesQueries.GetSalesByCategory
{
    public sealed class GetSalesByCategoryQueryHandler : IRequestHandler<GetSalesByCategoryQuery, Result<SalesByCategoryReportDto>>
    {
        private readonly IReportsRepository _reportsRepo;

        public GetSalesByCategoryQueryHandler(IReportsRepository reportsRepo) => _reportsRepo = reportsRepo;

        public async Task<Result<SalesByCategoryReportDto>> Handle(GetSalesByCategoryQuery request, CancellationToken cancellationToken)
        {
            var report = await _reportsRepo.GetSalesByCategoryAsync(
                request.FromDate, request.ToDate, request.LocationId, request.SortBy, cancellationToken);

            return Result<SalesByCategoryReportDto>.Success(report);
        }
    }
}
