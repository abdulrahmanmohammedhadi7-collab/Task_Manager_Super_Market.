using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Customers.Queries.GetAllCustomers
{
    public class GetCustomersHandler : IRequestHandler<GetCustomersQuery, IReadOnlyList<CustomerDto>>
    {
        private readonly IGenericRepository<Customer> _repository;

        public GetCustomersHandler(IGenericRepository<Customer> repository)
        {
            _repository = repository;
        }

        public async Task<IReadOnlyList<CustomerDto>> Handle(GetCustomersQuery request, CancellationToken cancellationToken)
        {
            var customers = await _repository.GetAllAsync();

            return customers.Select(c => new CustomerDto
            {
                CustomerId = c.CustomerId,
                Name = c.Name,
                Phone = c.Phone,
                CurrentBalanceYER = c.CurrentBalanceYer,
                CurrentBalanceSAR = c.CurrentBalanceSar,
                IsActive = c.IsActive
            }).ToList();
        }
    }
}
