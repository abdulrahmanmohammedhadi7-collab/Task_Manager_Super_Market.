using Application.Common.Models;
using Application.DTOs.Periods_Registers_Locations;
using MediatR;


namespace Application.Features.Registers.Queries.GetRegisters
{
    public sealed record GetRegistersQuery(int? LocationId = null)
        : IRequest<Result<IReadOnlyList<RegisterListItemDto>>>;
}
