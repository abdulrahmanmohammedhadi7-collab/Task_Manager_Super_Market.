using Application.Common.Models;
using Application.DTOs.Currencies;
using MediatR;


namespace Application.Features.Currencies.Queries.GetBaseCurrency
{
    public sealed record GetBaseCurrencyQuery() : IRequest<Result<CurrencyDto>>;
}
