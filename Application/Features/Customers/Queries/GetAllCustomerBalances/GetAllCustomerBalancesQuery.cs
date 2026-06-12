using Application.DTOs;
using MediatR;


namespace Application.Features.Customers.Queries.GetAllCustomerBalances
{
    public record GetAllCustomerBalancesQuery() : IRequest<IReadOnlyList<CustomerBalanceDto>>;
}
