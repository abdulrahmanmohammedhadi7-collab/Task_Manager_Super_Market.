using Application.Common.Models;
using MediatR;


namespace Application.Features.Customers.Commands.CreateCustomers
{
    public sealed record CreateCustomerCommand(
        string Name, string Phone, decimal CreditLimit) 
        : IRequest<Result<int>>;
}
