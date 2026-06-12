using Application.DTOs;
using Application.Interfaces;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Customers.Queries.GetAllCustomerBalances
{
    public class GetAllCustomerBalancesHandler : IRequestHandler<GetAllCustomerBalancesQuery, IReadOnlyList<CustomerBalanceDto>>
    {
        private readonly ICustomerRepository _repo;
        public GetAllCustomerBalancesHandler(ICustomerRepository repo) => _repo = repo;

        public async Task<IReadOnlyList<CustomerBalanceDto>> Handle(GetAllCustomerBalancesQuery request, CancellationToken cancellationToken)
        {
            var balances = await _repo.GetAllCustomerBalancesAsync();

            return balances.Select(b => new CustomerBalanceDto
            {
                CustomerId = b.CustomerId,
                Name = b.Name,
                CurrentBalanceYER = b.CurrentBalanceYer,
                CurrentBalanceSAR = b.CurrentBalanceSar,
                TotalBalanceYER = b.TotalBalanceYer
            }).ToList();
        }
    }
}
