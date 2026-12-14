using Application.Common.Models;
using MediatR;

namespace Application.Features.Currencies.Commands.UpdateCurrency
{
    public sealed record UpdateCurrencyCommand(
        int CurrencyId,
        string CurrencyCode,
        string CurrencyName,
        string? Symbol
    ) : IRequest<Result<bool>>;
}
