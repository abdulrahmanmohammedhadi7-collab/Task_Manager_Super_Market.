using Application.Common.Models;
using MediatR;

namespace Application.Features.FinancialAccounts.Commands.ReactivateAccount
{
   public sealed record ReactivateAccountCommand(int AccountId) : IRequest<Result<bool>>;
}
