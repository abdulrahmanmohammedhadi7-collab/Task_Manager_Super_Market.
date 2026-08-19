using Application.DTOs;
using MediatR;


namespace Application.Features.Customers.Queries.GetAllCustomers
{
    public sealed record GetCustomersQuery() : IRequest<IReadOnlyList<CustomerDto>>;
}
