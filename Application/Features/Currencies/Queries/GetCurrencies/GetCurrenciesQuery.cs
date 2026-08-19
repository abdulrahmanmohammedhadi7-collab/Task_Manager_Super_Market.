using Application.DTOs;
using MediatR;


namespace Application.Features.Currencies.Queries.GetCurrencies
{
    public sealed record GetCurrenciesQuery() : IRequest<IReadOnlyList<CurrencyDto>>;
}
