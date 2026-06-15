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

    public class CurrencyRepository : GenericRepository<Currency>, ICurrencyRepository
    {
        public CurrencyRepository(AppDbContext dbContext) : base(dbContext)
        {
        }
        public async Task<bool> IsCodeUniqueAsync(string code, int? excludeId = null)
        {
            return !await _dbSet.AsNoTracking()
                .AnyAsync(c => c.CurrencyCode == code && c.CurrencyId != excludeId);
        }

        public async Task<bool> IsNameUniqueAsync(string name, int? excludeId = null)
        {
            return !await _dbSet.AsNoTracking()
                .AnyAsync(c => c.CurrencyName == name && c.CurrencyId != excludeId);
        }
    }
}