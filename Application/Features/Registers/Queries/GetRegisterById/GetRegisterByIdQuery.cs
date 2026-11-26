

using Application.Common.Models;
using Application.DTOs.Periods_Registers_Locations;
using MediatR;

namespace Application.Features.Registers.Queries.GetRegisterById
{
    public sealed record GetRegisterByIdQuery(int RegisterId) : IRequest<Result<RegisterDetailsDto>>;
}
