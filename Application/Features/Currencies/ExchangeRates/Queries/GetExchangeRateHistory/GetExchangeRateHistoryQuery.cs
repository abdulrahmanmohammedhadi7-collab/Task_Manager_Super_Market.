using Application.DTOs;
using MediatR;

namespace Application.Features.Currencies.ExchangeRates.Queries.GetExchangeRateHistory
{
    public sealed record GetExchangeRateHistoryQuery(int CurrencyId) : IRequest<IReadOnlyList<ExchangeRateHistoryDto>>;
}
