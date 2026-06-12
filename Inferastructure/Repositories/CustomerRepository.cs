using Application.Interfaces;
using Domain.Entities;
using Domain.Entities_Views;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Inferastructure.Repositories
{
    public class CustomerRepository : GenericRepository<Customer>, ICustomerRepository
    {
        public CustomerRepository(AppDbContext dbContext) : base(dbContext) { }

        public async Task<IReadOnlyList<ViewCustomerBalance>> GetAllCustomerBalancesAsync()
        {
            return await _dbContext.ViewCustomerBalances.AsNoTracking().OrderByDescending(c => c.TotalBalanceYer).ToListAsync();
        }

        public async Task<ViewCustomerCreditStatus?> GetCustomerCreditStatusAsync(int customerId)
        {
            return await _dbContext.ViewCustomerCreditStatuses.AsNoTracking().FirstOrDefaultAsync(c => c.CustomerId == customerId);
        }
        public async Task<(IReadOnlyList<Customer> Items, int TotalCount)> SearchCustomersPagedAsync(string? searchTerm, int pageNumber, int pageSize)
        {
            var query = _dbContext.Customers.AsNoTracking().Where(c => c.IsActive == true);

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                query = query.Where(c => c.Name.Contains(searchTerm) || c.Phone.Contains(searchTerm));
            }

            int totalCount = await query.CountAsync();
            var items = await query.OrderBy(c => c.Name).Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync();

            return (items, totalCount);
        }

        public async Task<bool> IsNameUniqueAsync(string name, int? excludeId = null)
        {
            return !await _dbContext.Customers.AsNoTracking()
                .AnyAsync(c => c.Name == name && c.CustomerId != excludeId);
        }

        public async Task<bool> IsPhoneUniqueAsync(string phone, int? excludeId = null)
        {
            return !await _dbContext.Customers.AsNoTracking()
                .AnyAsync(c => c.Phone == phone && c.CustomerId != excludeId);
        }

        
    }
}
