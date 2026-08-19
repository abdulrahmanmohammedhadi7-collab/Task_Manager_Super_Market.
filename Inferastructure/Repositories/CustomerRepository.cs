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

        public async Task<IReadOnlyList<CustomerBalanceDto>> GetAllCustomerBalancesAsync()
        {
            return await _dbContext.ViewCustomerBalances
                .AsNoTracking()
                .OrderByDescending(c => c.TotalBalanceYer)
                .Select(b => new CustomerBalanceDto
                {
                    CustomerId = b.CustomerId,
                    Name = b.Name,
                    CurrentBalanceYER = b.CurrentBalanceYer,
                    CurrentBalanceSAR = b.CurrentBalanceSar,
                    TotalBalanceYER = b.TotalBalanceYer
                })
                .ToListAsync();
        }
        public async Task<ViewCustomerCreditStatus?> GetCustomerCreditStatusAsync(int customerId)
        {
            return await _dbContext.ViewCustomerCreditStatuses.AsNoTracking().FirstOrDefaultAsync(c => c.CustomerId == customerId);
        }

    }
}
