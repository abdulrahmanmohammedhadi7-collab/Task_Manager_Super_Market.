

using Application.Common.Models;
using MediatR;

namespace Application.Features.Periods.Commands.DeactivatePeriod
{
    public sealed record DeactivatePeriodCommand(int PeriodId) : IRequest<Result<bool>>;
}
