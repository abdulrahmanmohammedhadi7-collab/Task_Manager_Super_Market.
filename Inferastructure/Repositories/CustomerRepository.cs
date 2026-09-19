using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using Domain.Entities_Views;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;


namespace Inferastructure.Repositories
{
    public class CustomerRepository : GenericRepository<Customer>, ICustomerRepository
    {
        public CustomerRepository(AppDbContext dbContext) : base(dbContext) { }
        public async Task<CustomerDetailsDto?> GetCustomerDetailsWithBalanceAsync(int customerId)
        {
            return await _dbContext.ViewCustomerFullDetails
                .AsNoTracking()
                .Where(v => v.CustomerID == customerId)
                .Select(v => new CustomerDetailsDto
                {
                    CustomerId = v.CustomerID,
                    Name = v.Name,
                    Phone = v.Phone,
                    IsActive = v.IsActive,

                    // الأرصدة
                    OpeningBalance = v.OpeningBalance,
                    TotalCreditSales = v.TotalCreditSales,
                    TotalPayments = v.TotalPayments,
                    NetBalance = v.NetBalance, // הצافي جاهز מן الـ View

                    // الـ Audit
                    CreatedAt = v.CreatedAt,
                    CreatedBy = v.CreatedBy,
                    LastModified = v.LastModified,
                    UserModified = v.UserModified,
                    DeactivatedByUserId = v.DeactivatedByUserID,
                    DeactivatedDate = v.DeactivatedDate
                })
                .FirstOrDefaultAsync();
        }
        public async Task<bool> HasAnyOutstandingBalanceAsync(int customerId)
        {
            // نستخدم הـ View أيضاً כאن لسرعة الحصول على الصافي فقط!
          return await _dbContext.ViewCustomerFullDetails
                .AsNoTracking()
                .AnyAsync(v => v.CustomerID == customerId && v.NetBalance != 0);

        }

    }
}
