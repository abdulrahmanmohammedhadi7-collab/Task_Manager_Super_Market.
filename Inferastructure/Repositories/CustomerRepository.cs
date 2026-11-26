using Application.DTOs.Customers;
using Microsoft.EntityFrameworkCore;
using Application.Interfaces.Persistence;
using Domain.Entities;
using Inferastructure.Data;


namespace Inferastructure.Repositories
{
    public class CustomerRepository : GenericRepository<Customer>, ICustomerRepository
    {
        public CustomerRepository(AppDbContext dbContext) : base(dbContext) { }
        public async Task<CustomerDetailsDto?> GetCustomerDetailsWithBalanceAsync(int customerId)
        {
            return await _dbContext.ViewCustomerFullDetails
                .AsNoTracking()
                .Where(v => v.CustomerId == customerId)
                .Select(v => new CustomerDetailsDto(
                    v.CustomerId,
                    v.Name,
                    v.Phone,
                    v.IsActive,
                    v.CreditLimit,
                    v.OpeningBalance,
                    v.RemainingOpeningBalance,
                    v.TotalCreditSales,
                    v.TotalPayments,
                    v.NetBalance,
                    v.CreatedAt,
                    v.CreatedBy,
                    v.LastModified,
                    v.UserModified,
                    v.DeactivatedByUserId,
                    v.DeactivatedDate
                ))
                .FirstOrDefaultAsync();
        }
        public async Task<bool> HasAnyOutstandingBalanceAsync(int customerId)
        {
            // نستخدم הـ View أيضاً כאن لسرعة الحصول على الصافي فقط!
          return await _dbContext.ViewCustomerFullDetails
                .AsNoTracking()
                .AnyAsync(v => v.CustomerId == customerId && v.NetBalance != 0);

        }

  

    }
}
