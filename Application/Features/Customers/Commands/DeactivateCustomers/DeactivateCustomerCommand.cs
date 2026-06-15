using Application.DTOs;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Customers.Commands.DeactivateCustomers
{
    public record DeactivateCustomerCommand(int CustomerId) : IRequest<ActionResponse>;
}
