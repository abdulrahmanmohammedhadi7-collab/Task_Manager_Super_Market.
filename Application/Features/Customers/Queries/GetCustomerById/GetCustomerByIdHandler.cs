using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.Customers.Queries.GetCustomerById
{
    public class GetCustomerByIdHandler : IRequestHandler<GetCustomerByIdQuery,Result<CustomerDetailsDto>>
    {
        private readonly ICustomerRepository _customerRepo;
        public GetCustomerByIdHandler(ICustomerRepository repo) => _customerRepo = repo;

        public async Task<Result<CustomerDetailsDto>> Handle(GetCustomerByIdQuery request, CancellationToken cancellationToken)
        {
            var customerDto = await _customerRepo.GetCustomerDetailsWithBalanceAsync(request.CustomerId);

            if (customerDto == null)
                return Result<CustomerDetailsDto>.Failure("العميل غير موجود.", 404);

            return Result<CustomerDetailsDto>.Success(customerDto);
        }


    }
}
