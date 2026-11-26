using Application.DTOs.Lookups;
using MediatR;


namespace Application.Features.Lookups.Queries.GetAccountTypes
{
    public sealed record GetAccountTypeQuery() : IRequest<IReadOnlyList<ReferenceItemDto>>;
  
}
