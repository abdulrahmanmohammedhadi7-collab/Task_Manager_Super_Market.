using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Customers.Commands.CreateCustomers
{
    public record CreateCustomerCommand(string Name, string Phone, decimal CreditLimitYER, decimal CreditLimitSAR) : IRequest<int>;
}
