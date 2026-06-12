using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.Customers.Queries.GetCustomerById
{
    public class GetCustomerByIdHandler : IRequestHandler<GetCustomerByIdQuery, CustomerDetailsDto>
    {
        private readonly ICustomerRepository _repo;
        public GetCustomerByIdHandler(ICustomerRepository repo) => _repo = repo;

        public async Task<CustomerDetailsDto> Handle(GetCustomerByIdQuery request, CancellationToken cancellationToken)
        {
            var customer = await _repo.GetAsync(c => c.CustomerId == request.CustomerId);
            if (customer == null) 
                throw new NotFoundException(nameof(Customer), request.CustomerId);

            var creditStatus = await _repo.GetCustomerCreditStatusAsync(request.CustomerId);

            return new CustomerDetailsDto
            {
                CustomerId = customer.CustomerId,
                Name = customer.Name,
                Phone = customer.Phone,
                IsActive = customer.IsActive,
                CurrentBalanceYER = customer.CurrentBalanceYer,
                CurrentBalanceSAR = customer.CurrentBalanceSar,
                OpeningBalanceYer = customer.OpeningBalanceYer,
                OpeningBalanceSar = customer.OpeningBalanceSar,
                CreditLimitYer = customer.CreditLimitYer,
                CreditLimitSar = customer.CreditLimitSar,
                CreatedAt = customer.CreatedAt,
                CreatedBy = customer.CreatedBy,
                LastModified = customer.LastModified,
                UserModified = customer.UserModified,
                DeactivatedByUserId = customer.DeactivatedByUserId,
                DeactivatedDate = customer.DeactivatedDate

            };
        }
    }
}
