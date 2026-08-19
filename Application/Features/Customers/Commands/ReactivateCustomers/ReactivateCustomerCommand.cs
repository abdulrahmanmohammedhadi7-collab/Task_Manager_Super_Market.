using Application.Common.Models;
using MediatR;

namespace Application.Features.Customers.Commands.ReactivateCustomers
{
    public sealed record ReactivateCustomerCommand(int CustomerId) : IRequest<Result<bool>>;

}
