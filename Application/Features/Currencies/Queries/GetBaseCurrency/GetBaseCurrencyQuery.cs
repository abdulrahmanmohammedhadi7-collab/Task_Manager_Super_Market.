using Application.DTOs;
using MediatR;


namespace Application.Features.Currencies.Queries.GetBaseCurrency
{
    public record GetBaseCurrencyQuery() : IRequest<CurrencyDto>;
}
