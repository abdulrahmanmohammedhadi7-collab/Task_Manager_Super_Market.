using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Customers.Commands.UpdateCustomers
{ 
    public record UpdateCustomerCommand(int CustomerId, string Name, string Phone, decimal CreditLimitYER, decimal CreditLimitSAR) : IRequest<bool>;
}
