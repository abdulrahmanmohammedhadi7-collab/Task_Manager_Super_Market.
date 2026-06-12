using Application.DTOs;
using MediatR;


namespace Application.Features.Customers.Queries.GetCustomerById
{
    public record GetCustomerByIdQuery(int CustomerId) : IRequest<CustomerDetailsDto>;

}
