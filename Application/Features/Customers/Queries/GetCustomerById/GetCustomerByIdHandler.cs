using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.Customers.Queries.GetCustomerById
{
    public class GetCustomerByIdHandler : IRequestHandler<GetCustomerByIdQuery,Result<CustomerDetailsDto>>
    {
        private readonly ICustomerRepository _repo;
        public GetCustomerByIdHandler(ICustomerRepository repo) => _repo = repo;

        public async Task<Result<CustomerDetailsDto>> Handle(GetCustomerByIdQuery request, CancellationToken cancellationToken)
        {
            var customer = await _repo.GetAsync(
               predicate: c => c.CustomerId == request.CustomerId,

               selector: v => new CustomerDetailsDto
               {
                   CustomerId = v.CustomerId,
                   Name = v.Name,
                   Phone = v.Phone,
                   IsActive = v.IsActive,
                   CurrentBalanceYER = v.CurrentBalanceYer,
                   CurrentBalanceSAR = v.CurrentBalanceSar,
                   OpeningBalanceYer = v.OpeningBalanceYer,
                   OpeningBalanceSar = v.OpeningBalanceSar,
                   CreditLimitYer = v.CreditLimitYer,
                   CreditLimitSar = v.CreditLimitSar,
                   CreatedAt = v.CreatedAt,
                   CreatedBy = v.CreatedBy,
                   LastModified = v.LastModified,
                   UserModified = v.UserModified,
                   DeactivatedByUserId = v.DeactivatedByUserId,
                   DeactivatedDate = v.DeactivatedDate,
               });

            if (customer == null)
                return Result<CustomerDetailsDto>.Failure("لا يمكن جلب معلومات العميل لانه غير موجود", 404);
           
            return Result<CustomerDetailsDto>.Success(customer);
        }
    }
}
