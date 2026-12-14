using Application.Common.Models;
using Application.DTOs.Reports.SalesReports;
using MediatR;


namespace Application.Features.Reports.Queries.SalesQueries.GetSalesByProduct
{
    public sealed record GetSalesByProductQuery(
    DateTime FromDate,
    DateTime ToDate,
    int? LocationId = null,
    int? CategoryId = null,
    string? SearchTerm = null,
    string SortBy = "Revenue",
    int PageNumber = 1,
    int PageSize = 20
) : IRequest<Result<SalesByProductReportDto>>;
}
