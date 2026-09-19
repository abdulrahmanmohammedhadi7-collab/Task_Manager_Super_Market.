

using Application.Common.Models;
using MediatR;

namespace Application.Features.OpeningBalances.Commands.UpdateOpeningBalance
{
   public sealed record UpdateOpeningBalanceCommand(int BalanceId, decimal NewAmount) : IRequest<Result<bool>>;
}
