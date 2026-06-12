using Application.Interfaces;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;


namespace Inferastructure.Repositories
{
    public class TaxClassRepository : GenericRepository<TaxClass>, ITaxClassRepository
    {
        public TaxClassRepository(AppDbContext dbContext) : base(dbContext) { }

    }
}
