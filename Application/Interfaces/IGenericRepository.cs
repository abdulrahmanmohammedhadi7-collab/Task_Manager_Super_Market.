using System.Linq.Expressions;

namespace Application.Interfaces
{
    public interface IGenericRepository<T>
     where T : class
    {
        Task<T?> GetByIdAsync(int id);
        Task<T?> GetAsync(Expression<Func<T, bool>> predicate);
        Task<IReadOnlyList<T>> GetAllAsync(bool trackChanges = false);
        Task<T> AddAsync(T entity);
        Task UpdateAsync(T entity);

        Task<bool> AnyAsync(Expression<Func<T, bool>> predicate);
        Task SaveChangesAsync(); 
    }
}