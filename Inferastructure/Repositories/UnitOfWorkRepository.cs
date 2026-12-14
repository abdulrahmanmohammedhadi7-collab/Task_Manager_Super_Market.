using System.Data;
using Application.Exceptions;
using Application.Interfaces.Persistence;
using Inferastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Inferastructure.Repositories;

public class UnitOfWorkRepository : IUnitOfWork, IDisposable
{
    private const int DefaultLockTimeoutMs = 10_000;

    private readonly AppDbContext _context;
    private IDbContextTransaction? _currentTransaction;

    public UnitOfWorkRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction != null) return;
        _currentTransaction = await _context.Database.BeginTransactionAsync(cancellationToken);
    }

    public async Task AcquireLocksAsync(IEnumerable<string> resourceKeys, CancellationToken cancellationToken = default)
    {
        if (resourceKeys == null) return;

        var orderedKeys = resourceKeys
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(k => k, StringComparer.Ordinal)
            .ToList();

        if (orderedKeys.Count == 0) return;

        if (_currentTransaction == null)
            throw new InvalidOperationException("يجب فتح ترانزاكشن عبر BeginTransactionAsync قبل استدعاء AcquireLocksAsync.");

        var connection = _context.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
            await connection.OpenAsync(cancellationToken);

        var dbTransaction = _currentTransaction.GetDbTransaction();

        foreach (var resourceKey in orderedKeys)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = dbTransaction;
            command.CommandType = CommandType.StoredProcedure;
            command.CommandText = "sp_getapplock";

            var pResource = command.CreateParameter();
            pResource.ParameterName = "@Resource";
            pResource.DbType = DbType.String;
            pResource.Size = 255;
            pResource.Value = resourceKey;
            command.Parameters.Add(pResource);

            var pLockMode = command.CreateParameter();
            pLockMode.ParameterName = "@LockMode";
            pLockMode.DbType = DbType.String;
            pLockMode.Size = 32;
            pLockMode.Value = "Exclusive";
            command.Parameters.Add(pLockMode);

            var pLockOwner = command.CreateParameter();
            pLockOwner.ParameterName = "@LockOwner";
            pLockOwner.DbType = DbType.String;
            pLockOwner.Size = 32;
            pLockOwner.Value = "Transaction";
            command.Parameters.Add(pLockOwner);

            var pLockTimeout = command.CreateParameter();
            pLockTimeout.ParameterName = "@LockTimeout";
            pLockTimeout.DbType = DbType.Int32;
            pLockTimeout.Value = DefaultLockTimeoutMs;
            command.Parameters.Add(pLockTimeout);

            var pReturn = command.CreateParameter();
            pReturn.ParameterName = "@ReturnValue";
            pReturn.DbType = DbType.Int32;
            pReturn.Direction = ParameterDirection.ReturnValue;
            command.Parameters.Add(pReturn);

            try
            {
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            catch (SqlException sqlEx) when (sqlEx.Number is 1205 or 1222)
            {
                throw new ConcurrencyConflictException(
                    "تداخلت العملية مع عملية متزامنة أخرى، يرجى إعادة المحاولة.", sqlEx);
            }

            int lockResult = pReturn.Value is int val ? val : -999;
            if (lockResult < 0)
            {
                throw new ConcurrencyConflictException(
                    "تعذّر إتمام العملية حالياً بسبب ازدحام متزامن على نفس البيانات، يرجى إعادة المحاولة.");
            }
        }
    }

    public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            if (_currentTransaction != null)
                await _currentTransaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
        finally
        {
            DisposeTransaction();
        }
    }

    public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (_currentTransaction != null)
                await _currentTransaction.RollbackAsync(cancellationToken);
        }
        finally
        {
            DisposeTransaction();
        }
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.SaveChangesAsync(cancellationToken);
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

    private void DisposeTransaction()
    {
        if (_currentTransaction != null)
        {
            _currentTransaction.Dispose();
            _currentTransaction = null;
        }
    }

    public void Dispose()
    {
        DisposeTransaction();
    }
}