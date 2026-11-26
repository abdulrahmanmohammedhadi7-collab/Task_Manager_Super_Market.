using Application.Common.Models;
using System.Linq.Expressions;

namespace Application.Interfaces.Persistence
{
    public interface IGenericRepository<T>
     where T : class
    {
        Task<T?> GetByIdAsync(int id);
        Task<T?> GetTrackedAsync(Expression<Func<T, bool>> predicate);
        Task<List<T>> GetListTrackedAsync(Expression<Func<T, bool>> predicate);
        Task<TResult?> GetAsync<TResult>(Expression<Func<T, bool>> predicate,Expression<Func<T, TResult>> selector);
        Task<IReadOnlyList<TResult>> GetAllAsync<TResult>(Expression<Func<T, TResult>> selector,Expression<Func<T, bool>>? predicate = null,Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null); 
        Task<T> AddAsync(T entity);
        Task UpdateAsync(T entity);
        Task<bool> AnyAsync(Expression<Func<T, bool>> predicate);
        Task SaveChangesAsync(); 
    }
}