using Application.DTOs;
using Domain.Entities;
using Domain.Entities_Views;


namespace Application.Interfaces
{
    public interface ICustomerRepository : IGenericRepository<Customer>
    {
        Task<IReadOnlyList<CustomerBalanceDto>> GetAllCustomerBalancesAsync();
        Task<ViewCustomerCreditStatus?> GetCustomerCreditStatusAsync(int customerId);
    }
}
