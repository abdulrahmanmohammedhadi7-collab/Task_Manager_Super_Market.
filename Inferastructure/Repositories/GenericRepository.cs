using Application.Exceptions;
using Application.Interfaces.Persistence;
using Inferastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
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
        public async Task<IReadOnlyList<TResult>> GetAllAsync<TResult>(Expression<Func<T, TResult>> selector, Expression<Func<T, bool>>? predicate = null, Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null)
        {
            var query = _dbSet.AsNoTracking();

            if (predicate != null)
            {
                query = query.Where(predicate);
            }

            if (orderBy != null)
            {
                query = orderBy(query);
            }

            return await query.Select(selector).ToListAsync();
        }
        public async Task<T?> GetByIdAsync(int id)
        {
            return await _dbSet.FindAsync(id);
        }
        public async Task<TResult?> GetAsync<TResult>(Expression<Func<T, bool>> predicate, Expression<Func<T, TResult>> selector)
        {
            return await _dbSet
                .AsNoTracking()
                .Where(predicate)
                .Select(selector)
                .FirstOrDefaultAsync();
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
            catch (DbUpdateConcurrencyException concurrencyEx)
            {
                throw new ConcurrencyConflictException(
                    "تم تعديل نفس البيانات من قبل مستخدم آخر في نفس اللحظة، يرجى إعادة المحاولة.", concurrencyEx);
            }
            catch (DbUpdateException dbUpdateEx) when (dbUpdateEx.InnerException is SqlException sqlEx)
            {
                if (sqlEx.Number == 547 && sqlEx.Message.Contains("FOREIGN KEY", StringComparison.OrdinalIgnoreCase))
                {
                    throw new ForeignKeyViolationException(
                        "لا يمكن إتمام العملية لأن أحد السجلات المرتبطة غير موجود أو غير صالح.");
                }

                if (sqlEx.Number is 1205 or 1222)
                {
                    throw new ConcurrencyConflictException(
                        "تداخلت العملية مع عملية متزامنة أخرى، يرجى إعادة المحاولة.", sqlEx);
                }

                throw;
            }
        }

        public async Task<bool> AnyAsync(Expression<Func<T, bool>> predicate)
        {

            return await _dbSet.AsNoTracking().AnyAsync(predicate);
        }

        public async Task<T?> GetTrackedAsync(Expression<Func<T, bool>> predicate)
        {
            return await _dbSet.FirstOrDefaultAsync(predicate);


        }

        public async Task<List<T>> GetListTrackedAsync(Expression<Func<T, bool>> predicate)
        {
            return await _dbSet.Where(predicate).ToListAsync();
        }
    }
}