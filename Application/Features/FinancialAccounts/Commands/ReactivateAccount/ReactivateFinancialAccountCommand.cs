using Application.Common.Models;
using MediatR;

namespace Application.Features.FinancialAccounts.Commands.ReactivateAccount
{
    public sealed record ReactivateFinancialAccountCommand(int AccountId) : IRequest<Result<bool>>;
}
