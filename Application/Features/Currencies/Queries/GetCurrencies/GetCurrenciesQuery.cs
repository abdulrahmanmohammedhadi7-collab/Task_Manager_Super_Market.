using Application.DTOs;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Currencies.Queries.GetCurrencies
{
    public record GetCurrenciesQuery() : IRequest<IReadOnlyList<CurrencyDto>>;
}
