
using Application.Common.Models;
using Application.DTOs.CashTransactions;
using MediatR;

namespace Application.Features.CashTransactions.Queries.GetCashTransactionsPaged
{
    public sealed record GetCashTransactionsPagedQuery(
        int? AccountId = null,
        int? MethodId = null,
        int? CurrencyId = null,
        int? PeriodId = null,
        int? ExpenseCategoryId = null,
        string? TransactionType = null,
        bool? IsIncome = null,
        DateTime? FromDate = null,
        DateTime? ToDate = null,
        bool? IsActive = true,
        int PageNumber = 1,
        int PageSize = 20
    ) : IRequest<Result<CashTransactionsReportDto>>;
}
