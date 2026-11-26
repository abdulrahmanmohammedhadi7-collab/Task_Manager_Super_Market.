using Application.Common.Models;
using Application.DTOs.Currencies;
using MediatR;


namespace Application.Features.Currencies.Queries.GetCurrencies
{
    public sealed record GetCurrenciesQuery() : IRequest<Result<IReadOnlyList<CurrencyDto>>>;
}
