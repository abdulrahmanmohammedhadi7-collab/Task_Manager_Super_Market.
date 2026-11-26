using Application.Interfaces.Services;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Inferastructure.Services
{
    public class SequenceGenerator : ISequenceGenerator
    {
        private readonly AppDbContext _context;

        public SequenceGenerator(AppDbContext context)
        {
            _context = context;
        }

        public async Task<string> GetNextReceiptNumberAsync(CancellationToken cancellationToken)
        {
            // 🌟 استدعاء الـ SEQUENCE من الـ SQL Server مباشرة 🌟
            // هذه الطريقة سريعة جداً و (Thread-Safe) 100%

            // נستخدم Dapper أو EF Core Dapper-like query. 
            // בـ EF Core 7 و 8 يمكننا استخدام SqlQueryRaw لجلب القيم المفردة بسهولة.

            var seqResult = await _context.Database.SqlQueryRaw<long>(
                "SELECT NEXT VALUE FOR Seq_SalesReceipt"
            ).FirstOrDefaultAsync(cancellationToken);

            // تنسيق الرقم ליصبح שكلاً جميلاً: INV-0000001
            // 'D7' تعني أن الرقم سيتكون מן 7 خانات، ويملأ الفراغات بأصفار.
            string formattedReceiptNumber = $"INV-{seqResult:D7}";

            return formattedReceiptNumber;
        }

        public async Task<string> GetNextReturnReceiptNumberAsync(CancellationToken cancellationToken = default)
        {
            var seqResult = await _context.Database.SqlQueryRaw<long>(
                "SELECT NEXT VALUE FOR Seq_SalesReturnReceipt"
            ).FirstOrDefaultAsync(cancellationToken);

            return $"RET-{seqResult:D7}";
        }

        public async Task<string> GetNextTransferNumberAsync(CancellationToken cancellationToken = default)
        {
            var connection = _context.Database.GetDbConnection();
            if (connection.State != System.Data.ConnectionState.Open)
                await connection.OpenAsync(cancellationToken);

            using var command = connection.CreateCommand();
            command.CommandText = "SELECT NEXT VALUE FOR dbo.Seq_TransferOrder";

            if (_context.Database.CurrentTransaction != null)
                command.Transaction = _context.Database.CurrentTransaction.GetDbTransaction();

            var result = await command.ExecuteScalarAsync(cancellationToken);
            long nextVal = Convert.ToInt64(result);

            return $"TRF-{nextVal:D7}";
        }

        public async Task<string> GetNextPurchaseInvoiceNumberAsync(CancellationToken cancellationToken = default)
        {
            var connection = _context.Database.GetDbConnection();
            if (connection.State != System.Data.ConnectionState.Open)
                await connection.OpenAsync(cancellationToken);

            using var command = connection.CreateCommand();
            command.CommandText = "SELECT NEXT VALUE FOR dbo.Seq_PurchaseInvoice";

            if (_context.Database.CurrentTransaction != null)
                command.Transaction = _context.Database.CurrentTransaction.GetDbTransaction();

            var result = await command.ExecuteScalarAsync(cancellationToken);
            long nextVal = Convert.ToInt64(result);

            return $"PUR-{nextVal:D7}";
        }

        public async Task<string> GetNextPurchaseReturnNumberAsync(CancellationToken cancellationToken = default)
        {
            var connection = _context.Database.GetDbConnection();
            if (connection.State != System.Data.ConnectionState.Open)
                await connection.OpenAsync(cancellationToken);

            using var command = connection.CreateCommand();
            command.CommandText = "SELECT NEXT VALUE FOR dbo.Seq_PurchaseReturn";

            if (_context.Database.CurrentTransaction != null)
                command.Transaction = _context.Database.CurrentTransaction.GetDbTransaction();

            var result = await command.ExecuteScalarAsync(cancellationToken);
            long nextVal = Convert.ToInt64(result);

            return $"PRET-{nextVal:D7}";
        }
    }
}
