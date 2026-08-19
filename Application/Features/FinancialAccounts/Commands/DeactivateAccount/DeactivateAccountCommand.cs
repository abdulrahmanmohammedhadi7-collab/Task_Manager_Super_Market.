using Application.Common.Models;
using MediatR;


namespace Application.Features.FinancialAccounts.Commands.DeactivateAccount
{
  public sealed record DeactivateAccountCommand(int AccountId) : IRequest<Result<bool>>;
}
