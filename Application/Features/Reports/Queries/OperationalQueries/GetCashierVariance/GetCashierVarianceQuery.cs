using Application.Common.Models;
using Application.DTOs.Reports.OperationalReports;
using MediatR;


namespace Application.Features.Reports.Queries.OperationalQueries.GetCashierVariance
{
    public sealed record GetCashierVarianceQuery(
      DateTime FromDate,
      DateTime ToDate,
      int? LocationId = null,
      int? CashierUserId = null,
      bool OnlyWithVariance = false
  ) : IRequest<Result<CashierVarianceReportDto>>;
}
