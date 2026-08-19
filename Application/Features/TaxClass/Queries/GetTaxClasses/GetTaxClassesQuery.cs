
using Application.DTOs;
using MediatR;

namespace Application.Features.TaxClass.Queries.GetTaxClasses
{
    public sealed record class GetTaxClassesQuery() : IRequest<IReadOnlyList<TaxClassDto>>;
   
}
