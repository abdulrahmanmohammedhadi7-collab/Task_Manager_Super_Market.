using Application.DTOs.Customers;
using Application.DTOs.Orders;
using Domain.Entities;


namespace Application.Interfaces.Persistence
{
    public interface ICustomerRepository : IGenericRepository<Customer>
    {
        Task<CustomerDetailsDto?> GetCustomerDetailsWithBalanceAsync(int customerId);
        Task<bool> HasAnyOutstandingBalanceAsync(int customerId);
    }
}
