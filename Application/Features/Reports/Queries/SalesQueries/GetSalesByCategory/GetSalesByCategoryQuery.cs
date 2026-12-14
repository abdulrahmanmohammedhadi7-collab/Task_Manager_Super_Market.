using Application.Common.Models;
using Application.DTOs.Reports.SalesReports;
using MediatR;


namespace Application.Features.Reports.Queries.SalesQueries.GetSalesByCategory
{
    public sealed record GetSalesByCategoryQuery(
     DateTime FromDate,
     DateTime ToDate,
     int? LocationId = null,
     string SortBy = "Revenue"
 ) : IRequest<Result<SalesByCategoryReportDto>>;
}
