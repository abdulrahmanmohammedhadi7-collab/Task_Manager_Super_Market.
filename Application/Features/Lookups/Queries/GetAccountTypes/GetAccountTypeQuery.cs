using Application.DTOs;
using MediatR;


namespace Application.Features.Lookups.Queries.GetAccountTypes
{
    public sealed record GetAccountTypeQuery() : IRequest<IReadOnlyList<ReferenceItemDto>>;
  
}
