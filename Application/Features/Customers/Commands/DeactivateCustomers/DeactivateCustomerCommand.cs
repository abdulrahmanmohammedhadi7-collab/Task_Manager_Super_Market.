using Application.Common.Models;
using MediatR;


namespace Application.Features.Customers.Commands.DeactivateCustomers
{
    public sealed record DeactivateCustomerCommand(int CustomerId) : IRequest<Result<bool>>;
}
