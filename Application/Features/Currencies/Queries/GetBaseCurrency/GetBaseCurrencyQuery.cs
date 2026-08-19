using Application.Common.Models;
using Application.DTOs;
using MediatR;


namespace Application.Features.Currencies.Queries.GetBaseCurrency
{
    public sealed record GetBaseCurrencyQuery() : IRequest<Result<CurrencyDto>>;
}
