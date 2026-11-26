

using Application.Common.Models;
using MediatR;

namespace Application.Features.Periods.Commands.OpenNewPeriod
{
    public sealed record OpenPeriodCommand(int RegisterId,string Name,decimal OpeningCashYER) : IRequest<Result<int>>;
}
