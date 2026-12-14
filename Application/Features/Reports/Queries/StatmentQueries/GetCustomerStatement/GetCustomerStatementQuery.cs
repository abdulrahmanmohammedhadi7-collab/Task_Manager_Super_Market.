using Application.Common.Models;
using Application.DTOs.Reports.StatementsReport;
using MediatR;


namespace Application.Features.Reports.Queries.StatmentQueries.GetCustomerStatement
{
    public sealed record GetCustomerStatementQuery(
      int CustomerId,
      DateTime FromDate,
      DateTime ToDate
  ) : IRequest<Result<CustomerStatementReportDto>>;
}
