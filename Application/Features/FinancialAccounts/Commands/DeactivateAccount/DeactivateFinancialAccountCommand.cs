using Application.Common.Models;
using MediatR;


namespace Application.Features.FinancialAccounts.Commands.DeactivateAccount
{
    public sealed record DeactivateFinancialAccountCommand(int AccountId) : IRequest<Result<bool>>;
}
