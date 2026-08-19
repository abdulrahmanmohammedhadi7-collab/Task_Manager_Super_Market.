using Application.Common.Models;
using MediatR;


namespace Application.Features.Customers.Commands.UpdateCustomers
{ 
    public sealed record UpdateCustomerCommand(int CustomerId, string Name, string Phone, decimal CreditLimitYER, decimal CreditLimitSAR) : IRequest<Result<bool>>;
}
