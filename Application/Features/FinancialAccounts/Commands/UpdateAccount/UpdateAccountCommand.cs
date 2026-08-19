using Application.Common.Models;
using MediatR;

namespace Application.Features.FinancialAccounts.Commands.UpdateAccount
{
    public sealed record UpdateAccountCommand(int AccountId, string AccountName, int AccountTypeId, int BaseCurrencyId) : IRequest<Result<bool>>;

}
