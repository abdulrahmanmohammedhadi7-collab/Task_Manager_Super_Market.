using Application.Common.Models;
using MediatR;


namespace Application.Features.Currencies.Commands.CreateCurrency
{

    public sealed record CreateCurrencyCommand(
        string CurrencyCode,
        string CurrencyName,
        string? Symbol,
        decimal? InitialExchangeRate = null
    ) : IRequest<Result<int>>;
}
