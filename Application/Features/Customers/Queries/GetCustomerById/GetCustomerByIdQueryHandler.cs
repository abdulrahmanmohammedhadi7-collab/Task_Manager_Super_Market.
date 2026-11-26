using Application.Common.Models;
using Application.DTOs.Customers;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Customers.Queries.GetCustomerById
{
    public class GetCustomerByIdQueryHandler : IRequestHandler<GetCustomerByIdQuery,Result<CustomerDetailsDto>>
    {
        private readonly ICustomerRepository _customerRepo;
        public GetCustomerByIdQueryHandler(ICustomerRepository repo) => _customerRepo = repo;

        public async Task<Result<CustomerDetailsDto>> Handle(GetCustomerByIdQuery request, CancellationToken cancellationToken)
        {
            if (request.CustomerId <= 0)
                return Result<CustomerDetailsDto>.Failure("رقم العميل غير صالح.", 400);

            var customerDto = await _customerRepo.GetCustomerDetailsWithBalanceAsync(request.CustomerId);

            if (customerDto == null)
                return Result<CustomerDetailsDto>.Failure("العميل غير موجود.", 404);

            return Result<CustomerDetailsDto>.Success(customerDto);
        }


    }
}
