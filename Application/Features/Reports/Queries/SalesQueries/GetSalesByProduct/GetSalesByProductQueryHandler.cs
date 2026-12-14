using Application.Common.Models;
using Application.DTOs.Reports.SalesReports;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Reports.Queries.SalesQueries.GetSalesByProduct
{
    public sealed class GetSalesByProductQueryHandler : IRequestHandler<GetSalesByProductQuery, Result<SalesByProductReportDto>>
    {
        private readonly IReportsRepository _reportsRepo;

        public GetSalesByProductQueryHandler(IReportsRepository reportsRepo) => _reportsRepo = reportsRepo;

        public async Task<Result<SalesByProductReportDto>> Handle(GetSalesByProductQuery request, CancellationToken cancellationToken)
        {
            var report = await _reportsRepo.GetSalesByProductAsync(
                request.FromDate, request.ToDate, request.LocationId, request.CategoryId,
                request.SearchTerm, request.SortBy, request.PageNumber, request.PageSize, cancellationToken);

            return Result<SalesByProductReportDto>.Success(report);
        }
    }
}
