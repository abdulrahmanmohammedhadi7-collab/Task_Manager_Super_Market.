using Application.Exceptions;
using Application.Interfaces;
using Inferastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq.Expressions;

namespace Inferastructure.Repositories
{
    public class GenericRepository<T> : IGenericRepository<T> where T : class
    {
        protected readonly AppDbContext _dbContext;
        protected readonly DbSet<T> _dbSet;

        public GenericRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
            _dbSet = _dbContext.Set<T>();
        }
        public async Task<IReadOnlyList<T>> GetAllAsync(bool trackChanges = false)
        {

            IQueryable<T> query = _dbSet;

            if (!trackChanges)
            {
                query = query.AsNoTracking();
            }

            return await query.ToListAsync();
        }
        public async Task<T?> GetByIdAsync(int id)
        {
            return await _dbSet.FindAsync(id);
        }
        public async Task<T?> GetAsync(Expression<Func<T, bool>> predicate)
        {
            return await _dbSet 
         .AsNoTracking()
         .FirstOrDefaultAsync(predicate);
        }
        public async Task<T> AddAsync(T entity)
        {
            await _dbSet.AddAsync(entity);
            return entity;
        }

        public async Task UpdateAsync(T entity)
        {
            _dbSet.Update(entity);
            await Task.CompletedTask;
        }

        public async Task SaveChangesAsync()
        {
            try
            {
                await _dbContext.SaveChangesAsync();
            }
            catch (DbUpdateException dbUpdateEx) when (dbUpdateEx.InnerException is SqlException sqlEx)
            {
                if (sqlEx.Number == 547)
                {
                    throw new ForeignKeyViolationException("لا يمكن إتمام العملية لأن أحد السجلات المرتبطة غير موجود أو غير صالح.");
                }

                throw;
            }
        }


        public async Task<bool> AnyAsync(Expression<Func<T, bool>> predicate)
        {
          
            return await _dbSet.AsNoTracking().AnyAsync(predicate);
        }
     
    }
}