using Domain.Entities;
using Domain.Entities_Views;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    public interface ICustomerRepository : IGenericRepository<Customer>
    {
        Task<bool> IsNameUniqueAsync(string name, int? excludeId = null);
        Task<bool> IsPhoneUniqueAsync(string phone, int? excludeId = null);
        Task<(IReadOnlyList<Customer> Items, int TotalCount)> SearchCustomersPagedAsync(string? searchTerm, int pageNumber, int pageSize);
        Task<IReadOnlyList<ViewCustomerBalance>> GetAllCustomerBalancesAsync();
        Task<ViewCustomerCreditStatus?> GetCustomerCreditStatusAsync(int customerId);
    }
}
