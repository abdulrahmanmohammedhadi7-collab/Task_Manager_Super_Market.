using Application.Common.Models;
using MediatR;


namespace Application.Features.Currencies.Commands.ReactivateCurrency
{

    public sealed record ReactivateCurrencyCommand(int CurrencyId) : IRequest<Result<bool>>;
}
