

using Application.Common.Models;
using Application.DTOs.Periods;
using MediatR;

namespace Application.Features.Periods.Commands.ClosePeriod
{
    public sealed record ClosePeriodCommand(int PeriodId,decimal ActualCashYER, string? ClosingNotes = null) : IRequest<Result<ClosePeriodResultDto>>;
}
