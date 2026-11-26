using Application.Common.Models;
using Application.DTOs.Periods;
using MediatR;


namespace Application.Features.Periods.Queries.GetPeriodSummaryById
{
    public sealed record GetPeriodSummaryByIdQuery(int PeriodId) : IRequest<Result<PeriodSummaryDto>>;
}
