
using Application.Common.Models;
using MediatR;

namespace Application.Features.OpeningBalances.Commands.DeactivateOpeningBalance
{
    public sealed record DeactivateOpeningBalanceCommand(int Id) : IRequest<Result<bool>>;
}
