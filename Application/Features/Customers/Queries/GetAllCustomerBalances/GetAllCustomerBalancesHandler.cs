using Application.DTOs;
using Application.Interfaces;
using MediatR;


namespace Application.Features.Customers.Queries.GetAllCustomerBalances
{
    public class GetAllCustomerBalancesHandler : IRequestHandler<GetAllCustomerBalancesQuery, IReadOnlyList<CustomerBalanceDto>>
    {
        private readonly ICustomerRepository _repo;
        public GetAllCustomerBalancesHandler(ICustomerRepository repo) => _repo = repo;

        public async Task<IReadOnlyList<CustomerBalanceDto>> Handle(GetAllCustomerBalancesQuery request, CancellationToken cancellationToken)
        {
            return await _repo.GetAllCustomerBalancesAsync();
        }
    }
}
