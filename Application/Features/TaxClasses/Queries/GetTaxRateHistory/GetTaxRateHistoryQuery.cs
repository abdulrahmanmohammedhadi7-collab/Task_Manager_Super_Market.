using Application.Common.Models;
using Application.DTOs;
using MediatR;

namespace Application.Features.TaxClasses.Queries.GetTaxRateHistory
{
    public sealed record GetTaxRateHistoryQuery(int TaxClassId) : IRequest<Result<IReadOnlyList<TaxRateDto>>>;
}
