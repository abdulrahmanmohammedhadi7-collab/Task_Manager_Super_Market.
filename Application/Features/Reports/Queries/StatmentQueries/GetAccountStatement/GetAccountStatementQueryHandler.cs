using Application.Common.Models;
using Application.DTOs.Reports.StatementsReport;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Reports.Queries.StatmentQueries.GetAccountStatement
{
    public sealed class GetAccountStatementQueryHandler : IRequestHandler<GetAccountStatementQuery, Result<AccountStatementReportDto>>
    {
        private readonly IReportsRepository _reportsRepo;
        public GetAccountStatementQueryHandler(IReportsRepository reportsRepo) => _reportsRepo = reportsRepo;

        public async Task<Result<AccountStatementReportDto>> Handle(GetAccountStatementQuery request, CancellationToken cancellationToken)
        {
            var report = await _reportsRepo.GetAccountStatementAsync(
                request.AccountId, request.FromDate, request.ToDate, cancellationToken);

            if (report == null)
                return Result<AccountStatementReportDto>.Failure("الحساب المالي المطلوب غير موجود.", 404);

            return Result<AccountStatementReportDto>.Success(report);
        }
    }
}
