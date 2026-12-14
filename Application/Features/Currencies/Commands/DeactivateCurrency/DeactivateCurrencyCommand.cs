using Application.Common.Models;
using MediatR;


namespace Application.Features.Currencies.Commands.DeactivateCurrency
{
    public sealed record DeactivateCurrencyCommand(int CurrencyId) : IRequest<Result<bool>>;
}
