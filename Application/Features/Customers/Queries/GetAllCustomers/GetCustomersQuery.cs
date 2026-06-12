using Application.DTOs;
using MediatR;


namespace Application.Features.Customers.Queries.GetAllCustomers
{
    public record GetCustomersQuery() : IRequest<IReadOnlyList<CustomerDto>>;
}
