
using Application.DTOs;
using MediatR;

namespace Application.Features.TaxClass.TaxRateHistory.Queries.GetCurrentTaxRates
{
    public sealed record GetCurrentTaxRatesQuery() : IRequest<IReadOnlyList<TaxRateDto>>;
}
