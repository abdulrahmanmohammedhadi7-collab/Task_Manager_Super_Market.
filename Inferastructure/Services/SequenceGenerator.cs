using System.Data;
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
            long nextVal = await GetNextValueAsync("dbo.Seq_SalesReceipt", cancellationToken);
            return $"INV-{nextVal:D7}";
        }

        public async Task<string> GetNextReturnReceiptNumberAsync(CancellationToken cancellationToken = default)
        {
            long nextVal = await GetNextValueAsync("dbo.Seq_SalesReturnReceipt", cancellationToken);
            return $"RET-{nextVal:D7}";
        }

        public async Task<string> GetNextTransferNumberAsync(CancellationToken cancellationToken = default)
        {
            long nextVal = await GetNextValueAsync("dbo.Seq_TransferOrder", cancellationToken);
            return $"TRF-{nextVal:D7}";
        }

        public async Task<string> GetNextPurchaseInvoiceNumberAsync(CancellationToken cancellationToken = default)
        {
            long nextVal = await GetNextValueAsync("dbo.Seq_PurchaseInvoice", cancellationToken);
            return $"PUR-{nextVal:D7}";
        }

        public async Task<string> GetNextPurchaseReturnNumberAsync(CancellationToken cancellationToken = default)
        {
            long nextVal = await GetNextValueAsync("dbo.Seq_PurchaseReturn", cancellationToken);
            return $"PRET-{nextVal:D7}";
        }

        private async Task<long> GetNextValueAsync(string sequenceName, CancellationToken cancellationToken)
        {
            var connection = _context.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
                await connection.OpenAsync(cancellationToken);

            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT NEXT VALUE FOR {sequenceName}";

            if (_context.Database.CurrentTransaction != null)
                command.Transaction = _context.Database.CurrentTransaction.GetDbTransaction();

            var result = await command.ExecuteScalarAsync(cancellationToken);
            return Convert.ToInt64(result);
        }
    }
}