using Application.Common.Models;
using MediatR;

namespace Application.Features.Currencies.ExchangeRates.Commands.AddExchangeRate
{
    public sealed record AddExchangeRateCommand(
        int CurrencyId,
        decimal RateToLocal
    ) : IRequest<Result<int>>;
}
