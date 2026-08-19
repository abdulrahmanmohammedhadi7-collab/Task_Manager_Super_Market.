using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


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
            return await _repository.GetAllAsync(c => new CustomerDto
            {
                CustomerId = c.CustomerId,
                Name = c.Name,
                Phone = c.Phone,
                CurrentBalanceYER = c.CurrentBalanceYer,
                CurrentBalanceSAR = c.CurrentBalanceSar,
                IsActive = c.IsActive
            });

           
        }
    }
}
