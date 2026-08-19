

using Application.DTOs;
using MediatR;

namespace Application.Features.TaxClass.TaxRateHistory.Queries.GetTaxRateHistory
{
    public record GetTaxRateHistoryQuery(int TaxClassId) : IRequest<IReadOnlyList<TaxRateDto>>;
}
