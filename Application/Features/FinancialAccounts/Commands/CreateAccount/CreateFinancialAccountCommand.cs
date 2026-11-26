using Application.Common.Models;
using MediatR;


namespace Application.Features.FinancialAccounts.Commands.CreateAccount
{

    public sealed record CreateFinancialAccountCommand(
        string AccountName,
        int AccountTypeId,
        int BaseCurrencyId
    ) : IRequest<Result<int>>;
}
