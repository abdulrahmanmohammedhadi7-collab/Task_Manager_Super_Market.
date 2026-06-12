using Application.Interfaces;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Inferastructure.Repositories
{
    public class PeriodRepository : GenericRepository<Period>, IPeriodRepository
    {
        public PeriodRepository(AppDbContext dbContext) : base(dbContext) { }

        public async Task<bool> HasOpenPeriodForUserAsync(int userId)
        {
            return await _dbContext.Periods
                .AsNoTracking()
                .AnyAsync(p => p.OpenedByUserId == userId && p.IsClosed == false && p.IsActive == true);
        }
    }
}
