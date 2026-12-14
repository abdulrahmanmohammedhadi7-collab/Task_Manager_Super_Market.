namespace Application.Interfaces.Persistence;

public interface IUnitOfWork
{
    // دالة لفتح الترانزاكشن
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);

    // دالة لأخذ أقفال معاملاتية حصرية بترتيب حتمي (sp_getapplock) تتحرر تلقائياً عند Commit/Rollback
    Task AcquireLocksAsync(IEnumerable<string> resourceKeys, CancellationToken cancellationToken = default);

    // دالة لاعتماد الترانزاكشن
    Task CommitTransactionAsync(CancellationToken cancellationToken = default);

    // دالة للتراجع
    Task RollbackTransactionAsync(CancellationToken cancellationToken = default);

    // دالة الحفظ
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}