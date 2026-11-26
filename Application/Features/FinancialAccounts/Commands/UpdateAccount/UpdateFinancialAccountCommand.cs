using Application.Common.Models;
using MediatR;

namespace Application.Features.FinancialAccounts.Commands.UpdateAccount
{

    public sealed record UpdateFinancialAccountCommand(
        int AccountId,
        string AccountName,
        int AccountTypeId,
        int BaseCurrencyId
    ) : IRequest<Result<bool>>;
}
