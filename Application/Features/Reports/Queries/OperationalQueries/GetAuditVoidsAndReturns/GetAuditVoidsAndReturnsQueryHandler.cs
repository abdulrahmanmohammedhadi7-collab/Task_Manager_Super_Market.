using Application.Common.Models;
using Application.DTOs.Reports.OperationalReports;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Reports.Queries.OperationalQueries.GetAuditVoidsAndReturns
{
    public sealed class GetAuditVoidsAndReturnsQueryHandler : IRequestHandler<GetAuditVoidsAndReturnsQuery, Result<AuditVoidsAndReturnsReportDto>>
    {
        private readonly IReportsRepository _repo;
        public GetAuditVoidsAndReturnsQueryHandler(IReportsRepository repo) => _repo = repo;

        public async Task<Result<AuditVoidsAndReturnsReportDto>> Handle(GetAuditVoidsAndReturnsQuery request, CancellationToken cancellationToken)
        {
            var report = await _repo.GetAuditVoidsAndReturnsAsync(
                request.FromDate, request.ToDate, request.LocationId, request.UserId, request.Category, cancellationToken);
            return Result<AuditVoidsAndReturnsReportDto>.Success(report);
        }
    }
}
