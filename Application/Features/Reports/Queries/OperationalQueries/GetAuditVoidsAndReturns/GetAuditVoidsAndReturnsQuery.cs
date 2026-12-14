using Application.Common.Models;
using Application.DTOs.Reports.OperationalReports;
using MediatR;

namespace Application.Features.Reports.Queries.OperationalQueries.GetAuditVoidsAndReturns
{
    public sealed record GetAuditVoidsAndReturnsQuery(
        DateTime FromDate,
        DateTime ToDate,
        int? LocationId = null,
        int? UserId = null,
        string Category = "All"
    ) : IRequest<Result<AuditVoidsAndReturnsReportDto>>;
}
