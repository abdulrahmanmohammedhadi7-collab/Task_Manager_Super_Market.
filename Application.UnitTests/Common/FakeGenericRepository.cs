using System.Linq.Expressions;
using Application.Interfaces.Persistence;
using Domain.Entities;

namespace Application.UnitTests.Common;

/// <summary>
/// مستودع وهمي في الذاكرة لاختبارات الوحدة، يدعم GetAsync و GetAllAsync مع Anonymous Types و OrderBy بشكل طبيعي 100%
/// </summary>
public class FakeGenericRepository<T> : IGenericRepository<T> where T : class
{
    public List<T> Store { get; } = new();
    public List<T> AddedItems { get; } = new();
    public int SaveChangesCallCount { get; private set; }
    public Action<T>? OnAdd { get; set; }

    public FakeGenericRepository(params T[] initialItems)
    {
        Store.AddRange(initialItems);
    }

    public void SetData(params T[] items)
    {
        Store.Clear();
        Store.AddRange(items);
    }

    public virtual Task<T?> GetByIdAsync(int id) => Task.FromResult(Store.FirstOrDefault());

    public virtual Task<T?> GetTrackedAsync(Expression<Func<T, bool>> predicate) =>
        Task.FromResult(Store.FirstOrDefault(predicate.Compile()));

    public virtual Task<List<T>> GetListTrackedAsync(Expression<Func<T, bool>> predicate) =>
        Task.FromResult(Store.Where(predicate.Compile()).ToList());

    public virtual Task<TResult?> GetAsync<TResult>(
        Expression<Func<T, bool>> predicate,
        Expression<Func<T, TResult>> selector)
    {
        var match = Store.FirstOrDefault(predicate.Compile());
        return Task.FromResult(match is null ? default : selector.Compile()(match));
    }

    public virtual Task<IReadOnlyList<TResult>> GetAllAsync<TResult>(
        Expression<Func<T, TResult>> selector,
        Expression<Func<T, bool>>? predicate = null,
        Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null)
    {
        IEnumerable<T> query = predicate is null ? Store : Store.Where(predicate.Compile());
        if (orderBy != null)
            query = orderBy(query.AsQueryable());

        IReadOnlyList<TResult> result = query.Select(selector.Compile()).ToList();
        return Task.FromResult(result);
    }

    public virtual Task<T> AddAsync(T entity)
    {
        OnAdd?.Invoke(entity);
        AddedItems.Add(entity);
        return Task.FromResult(entity);
    }

    public virtual Task UpdateAsync(T entity) => Task.CompletedTask;

    public virtual Task<bool> AnyAsync(Expression<Func<T, bool>> predicate) =>
        Task.FromResult(Store.Any(predicate.Compile()));

    public virtual Task SaveChangesAsync()
    {
        SaveChangesCallCount++;
        return Task.CompletedTask;
    }
}

public class FakeFinancialAccountRepository : FakeGenericRepository<FinancialAccount>, IFinancialAccountRepository
{
    public Dictionary<int, decimal> Balances { get; set; } = new();

    public FakeFinancialAccountRepository(params FinancialAccount[] initialItems) : base(initialItems) { }

    public Task<Dictionary<int, decimal>> GetAccountBalancesAsync(IEnumerable<int> accountIds) =>
        Task.FromResult(Balances);

    public Task<decimal> GetPeriodCashDrawerBalanceAsync(int periodId, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }
}
