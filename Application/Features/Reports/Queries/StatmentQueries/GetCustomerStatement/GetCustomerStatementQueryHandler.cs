using Application.Common.Models;
using Application.DTOs.Reports.StatementsReport;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Reports.Queries.StatmentQueries.GetCustomerStatement
{
    public sealed class GetCustomerStatementQueryHandler : IRequestHandler<GetCustomerStatementQuery, Result<CustomerStatementReportDto>>
    {
        private readonly IReportsRepository _reportsRepo;
        public GetCustomerStatementQueryHandler(IReportsRepository reportsRepo) => _reportsRepo = reportsRepo;

        public async Task<Result<CustomerStatementReportDto>> Handle(GetCustomerStatementQuery request, CancellationToken cancellationToken)
        {
            var report = await _reportsRepo.GetCustomerStatementAsync(
                request.CustomerId, request.FromDate, request.ToDate, cancellationToken);

            if (report == null)
                return Result<CustomerStatementReportDto>.Failure("العميل المطلوب غير موجود.", 404);

            return Result<CustomerStatementReportDto>.Success(report);
        }
    }
}
