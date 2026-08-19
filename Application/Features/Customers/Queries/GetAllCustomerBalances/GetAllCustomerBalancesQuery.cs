using Application.DTOs;
using MediatR;


namespace Application.Features.Customers.Queries.GetAllCustomerBalances
{
    public sealed record GetAllCustomerBalancesQuery() : IRequest<IReadOnlyList<CustomerBalanceDto>>;
}
