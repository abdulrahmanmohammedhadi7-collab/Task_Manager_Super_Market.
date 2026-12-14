using Application.Common.Models;
using Application.DTOs.Lookups;
using MediatR;


namespace Application.Features.Lookups.Queries.GetAccountTypes
{
    public sealed record GetAccountTypeQuery() : IRequest<Result<IReadOnlyList<ReferenceItemDto>>>;
  
}
