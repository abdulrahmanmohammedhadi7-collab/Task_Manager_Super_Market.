using Application.Common.Models;
using Application.DTOs.Customers;
using MediatR;


namespace Application.Features.Customers.Queries.GetAllCustomers
{
    public sealed record GetCustomersQuery() : IRequest<Result<IReadOnlyList<CustomerDto>>>;
}
