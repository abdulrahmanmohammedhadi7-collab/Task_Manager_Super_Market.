using Application.Common.Models;
using Application.DTOs.CashTransactions;
using Application.Interfaces.Persistence;
using MediatR;

namespace Application.Features.CashTransactions.Queries.GetCashTransactionsPaged
{
    public class GetCashTransactionsPagedQueryHandler
        : IRequestHandler<GetCashTransactionsPagedQuery, Result<CashTransactionsReportDto>>
    {
        private readonly ICashTransactionRepository _repo;
        public GetCashTransactionsPagedQueryHandler(ICashTransactionRepository repo) => _repo = repo;

        public async Task<Result<CashTransactionsReportDto>> Handle(
            GetCashTransactionsPagedQuery request, CancellationToken cancellationToken)
        {
            if (request.FromDate.HasValue && request.ToDate.HasValue && request.FromDate.Value.Date > request.ToDate.Value.Date)
                return Result<CashTransactionsReportDto>.Failure("تاريخ البداية يجب أن يكون قبل أو يساوي تاريخ النهاية.", 400);

            var report = await _repo.GetCashTransactionsPagedAsync(
                request.AccountId, request.MethodId, request.CurrencyId, request.PeriodId,
                request.ExpenseCategoryId, request.TransactionType, request.IsIncome,
                request.FromDate, request.ToDate, request.IsActive,
                request.PageNumber, request.PageSize, cancellationToken);

            return Result<CashTransactionsReportDto>.Success(report, 200, "تم جلب كشف حركات الصندوق والبنوك بنجاح.");
        }
    }
}
