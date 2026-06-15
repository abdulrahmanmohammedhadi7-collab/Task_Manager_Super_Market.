using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Currencies.Commands.CreateCurrency
{
    public record CreateCurrencyCommand(string CurrencyCode, string CurrencyName, string Symbol) : IRequest<int>;
}
