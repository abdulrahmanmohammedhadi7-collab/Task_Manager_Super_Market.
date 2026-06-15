using Application.DTOs;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.ExchangeRates.Queries.GetExchangeRateHistory
{
    public record GetExchangeRateHistoryQuery(int CurrencyId) : IRequest<IReadOnlyList<ExchangeRateHistoryDto>>;
}
