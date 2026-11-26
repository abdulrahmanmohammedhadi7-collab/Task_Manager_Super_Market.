using Application.Common.Models;
using Application.DTOs.Customers;
using Application.Interfaces.Persistence;
using Domain.Entities_Views;
using MediatR;

namespace Application.Features.Customers.Queries.GetAllCustomers
{
    public class GetCustomersQueryHandler: IRequestHandler<GetCustomersQuery, Result<IReadOnlyList<CustomerDto>>>
    {
        private readonly IGenericRepository<ViewCustomerFullDetails> _customerViewRepo;

        public GetCustomersQueryHandler(IGenericRepository<ViewCustomerFullDetails> repository)
        {
            _customerViewRepo = repository;
        }

        public async Task<Result<IReadOnlyList<CustomerDto>>> Handle(GetCustomersQuery request,CancellationToken cancellationToken)
        {
            var customers = await _customerViewRepo.GetAllAsync(
           selector: c => new CustomerDto
           {
               CustomerId = c.CustomerId,
               Name = c.Name,
               Phone = c.Phone,
               CreditLimit = c.CreditLimit,
               NetBalance = c.NetBalance,
               IsActive = c.IsActive
           },
           orderBy: q => q.OrderBy(c => c.Name));

            return Result<IReadOnlyList<CustomerDto>>.Success(customers, 200, "تم جلب قائمة العملاء بنجاح.");
        }
    }
}