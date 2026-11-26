using Application.Common.Models;
using MediatR;


namespace Application.Features.CashTransactions.Commands.CreateExpense
{
    public sealed record CreateExpenseCommand(
        int ExpenseCategoryId,
        int AccountId,
        int MethodId,
        int CurrencyId,
        decimal OriginalAmount,
        decimal? ExchangeRate,          // اختياري: لو null يقرأ من ExchangeRateCacheService
        int? PeriodId,                  // إلزامي فقط إذا AccountId == 1 (درج الكاشير)
        string? ReferenceNumber = null,
        string? Notes = null
    ) : IRequest<Result<int>>;
}
