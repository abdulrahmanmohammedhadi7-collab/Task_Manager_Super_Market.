using Application.Common.Models;
using Application.DTOs.Reports.StatementsReport;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Reports.Queries.StatmentQueries.GetSupplierStatement
{

    public sealed class GetSupplierStatementQueryHandler : IRequestHandler<GetSupplierStatementQuery, Result<SupplierStatementReportDto>>
    {
        private readonly IReportsRepository _reportsRepo;
        public GetSupplierStatementQueryHandler(IReportsRepository reportsRepo) => _reportsRepo = reportsRepo;

        public async Task<Result<SupplierStatementReportDto>> Handle(GetSupplierStatementQuery request, CancellationToken cancellationToken)
        {
            var report = await _reportsRepo.GetSupplierStatementAsync(
                request.SupplierId, request.CurrencyId, request.FromDate, request.ToDate, cancellationToken);

            if (report == null)
                return Result<SupplierStatementReportDto>.Failure("المورد أو العملة المطلوبة غير موجودة.", 404);

            return Result<SupplierStatementReportDto>.Success(report);
        }
    }
}
