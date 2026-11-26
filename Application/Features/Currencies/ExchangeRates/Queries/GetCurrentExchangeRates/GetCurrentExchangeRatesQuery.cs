using Application.Common.Models;
using Application.DTOs;
using MediatR;


namespace Application.Features.Currencies.ExchangeRates.Queries.GetCurrentExchangeRates
{
    public sealed record GetCurrentExchangeRatesQuery() : IRequest<Result<IReadOnlyList<CurrentExchangeRateDto>>>;
}
