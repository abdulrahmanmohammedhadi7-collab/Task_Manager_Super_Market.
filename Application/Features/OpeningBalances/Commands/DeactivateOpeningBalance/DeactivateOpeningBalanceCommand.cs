
using Application.Common.Models;
using MediatR;

namespace Application.Features.OpeningBalances.Commands.DeactivateOpeningBalance
{
    public sealed record DeactivateOpeningBalanceCommand(int Id, int? CustomerId = null, int? SupplierId = null) : IRequest<Result<bool>>;
}
