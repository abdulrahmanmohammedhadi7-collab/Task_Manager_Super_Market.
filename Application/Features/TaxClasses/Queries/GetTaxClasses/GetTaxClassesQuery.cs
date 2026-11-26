
using Application.Common.Models;
using Application.DTOs;
using MediatR;

namespace Application.Features.TaxClass.Queries.GetTaxClasses
{
    public sealed record GetTaxClassesQuery(bool? IsActive = null) : IRequest<Result<IReadOnlyList<TaxClassDto>>>;
}
