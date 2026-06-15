using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.ExchangeRates.Commands.AddExchangeRate
{
    public record AddExchangeRateCommand(int CurrencyId, decimal RateToLocal) : IRequest<bool>;
}
