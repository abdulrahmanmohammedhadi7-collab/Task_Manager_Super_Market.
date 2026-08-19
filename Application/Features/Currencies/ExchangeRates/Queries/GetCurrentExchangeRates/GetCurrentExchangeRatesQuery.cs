using Application.DTOs;
using MediatR;


namespace Application.Features.Currencies.ExchangeRates.Queries.GetCurrentExchangeRates
{
    public sealed record GetCurrentExchangeRatesQuery() : IRequest<IReadOnlyList<CurrentExchangeRateDto>>;
}
