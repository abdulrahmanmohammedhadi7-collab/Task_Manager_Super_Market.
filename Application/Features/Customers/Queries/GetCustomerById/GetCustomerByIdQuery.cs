using Application.Common.Models;
using Application.DTOs.Customers;
using MediatR;


namespace Application.Features.Customers.Queries.GetCustomerById
{
    public sealed record GetCustomerByIdQuery(int CustomerId) : IRequest<Result<CustomerDetailsDto>>;

}
