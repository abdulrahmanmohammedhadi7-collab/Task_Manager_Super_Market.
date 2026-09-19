using Application.DTOs;
using Domain.Entities;


namespace Application.Interfaces
{
    public interface ICustomerRepository : IGenericRepository<Customer>
    {
        Task<CustomerDetailsDto?> GetCustomerDetailsWithBalanceAsync(int customerId);
        // (دالة حساب הרصيد الصافي للتعطيل ما زالت موجودة كما هي)
        Task<bool> HasAnyOutstandingBalanceAsync(int customerId);
    }
}
