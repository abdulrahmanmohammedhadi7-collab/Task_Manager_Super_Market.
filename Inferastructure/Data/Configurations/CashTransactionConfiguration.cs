using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class CashTransactionConfiguration : IEntityTypeConfiguration<CashTransaction>
    {
        public void Configure(EntityTypeBuilder<CashTransaction> builder)
        {
            builder.ToTable("CashTransactions");
            builder.HasKey(e => e.TransactionId).HasName("PK__CashTran__55433A4B6A59699C");

            builder.HasIndex(e => new { e.AccountId, e.TransactionDate }, "IX_CashTransactions_AccountID_Date");

            builder.HasIndex(e => e.PeriodId, "IX_CashTransactions_PeriodID");
            builder.HasIndex(e => e.PaymentBatchId).HasDatabaseName("IX_CashTransactions_PaymentBatchID").HasFilter("[PaymentBatchID] IS NOT NULL");
            builder.HasIndex(e => e.OrderId).HasDatabaseName("IX_CashTransactions_OrderID").HasFilter("[OrderID] IS NOT NULL");
            builder.HasIndex(e => e.PurchaseInvoiceId).HasDatabaseName("IX_CashTransactions_PurchaseInvoiceID").HasFilter("[PurchaseInvoiceID] IS NOT NULL");



            builder.Property(e => e.TransactionId).HasColumnName("TransactionID");
            builder.Property(e => e.TransactionType).HasMaxLength(50).IsRequired();
            builder.Property(e => e.CashFlowDirection).HasMaxLength(20).IsRequired();
            builder.Property(e => e.ReferenceNumber).HasMaxLength(100).IsRequired(false);
            builder.Property(e => e.AccountId).HasColumnName("AccountID");
            builder.Property(e => e.TransferGroupId)
                .HasColumnType("uniqueidentifier")
                .IsRequired(false);
            builder.Property(e => e.AmountYer)
                .HasColumnType("decimal(18, 2)")
                .HasColumnName("AmountYER");
            builder.Property(e => e.CreatedAt)
                .HasPrecision(3)
                .HasDefaultValueSql("(sysdatetime())");
            builder.Property(e => e.CurrencyId).HasColumnName("CurrencyID");
            builder.Property(e => e.CustomerId).HasColumnName("CustomerID");
            builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
            builder.Property(e => e.DeactivatedDate).HasPrecision(3);
            builder.Property(e => e.ExchangeRateUsed)
                .HasDefaultValue(1m)
                .HasColumnType("decimal(18, 4)");
            builder.Property(e => e.ExpenseCategoryId).HasColumnName("ExpenseCategoryID");
            builder.Property(e => e.IsActive).HasDefaultValue(true);
            builder.Property(e => e.LastModified)
                .HasPrecision(3)
                .HasDefaultValueSql("(sysdatetime())");
            builder.Property(e => e.MethodId).HasColumnName("MethodID");
            builder.Property(e => e.OrderId).HasColumnName("OrderID");
            builder.Property(e => e.OriginalAmount).HasColumnType("decimal(18, 2)");
            builder.Property(e => e.PeriodId).HasColumnName("PeriodID");
            builder.Property(e => e.SupplierId).HasColumnName("SupplierID");
            builder.Property(e => e.TransactionDate)
                .HasPrecision(3)
                .HasDefaultValueSql("(sysdatetime())");
            builder.Property(e => e.TransactionType).HasMaxLength(50);
            builder.Property(e => e.IsActive).HasDefaultValue(true);





            builder.HasOne(d => d.Account).WithMany(p => p.CashTransactions)
                .HasForeignKey(d => d.AccountId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CashTrans__Accou__1AF3F935");

            builder.HasOne(e => e.PaymentBatch).WithMany(b => b.CashTransactions).HasForeignKey(e => e.PaymentBatchId).OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(e => e.CreatedByUser).WithMany().HasForeignKey(e => e.CreatedBy).OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(d => d.Currency).WithMany(p => p.CashTransactions)
                .HasForeignKey(d => d.CurrencyId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CashTrans__Curre__190BB0C3");

            builder.HasOne(d => d.Customer).WithMany(p => p.CashTransactions)
                .HasForeignKey(d => d.CustomerId)
                .HasConstraintName("FK__CashTrans__Custo__1CDC41A7");

            builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.CashTransactionDeactivatedByUsers)
                .HasForeignKey(d => d.DeactivatedByUserId)
                .HasConstraintName("FK__CashTrans__Deact__2759D01A");

            builder.HasOne(d => d.ExpenseCategory).WithMany(p => p.CashTransactions)
                .HasForeignKey(d => d.ExpenseCategoryId)
                .HasConstraintName("FK__CashTrans__Expen__1DD065E0");

            builder.HasOne(e => e.PaymentMethod).WithMany(p => p.CashTransactions).HasForeignKey(e => e.MethodId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(d => d.Order).WithMany(p => p.CashTransactions)
                .HasForeignKey(d => d.OrderId)
                .HasConstraintName("FK__CashTrans__Order__1EC48A19");

            builder.HasOne(d => d.Period).WithMany(p => p.CashTransactions)
                .HasForeignKey(d => d.PeriodId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CashTrans__Perio__17236851");

            builder.HasOne(d => d.TransferOrder)
                    .WithMany()
                    .HasForeignKey(d => d.TransferId)
                    .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(d => d.Supplier).WithMany(p => p.CashTransactions)
                .HasForeignKey(d => d.SupplierId)
                .HasConstraintName("FK__CashTrans__Suppl__1BE81D6E");

            builder.HasOne(e => e.UserModifiedByUser).WithMany().HasForeignKey(e => e.UserModified).OnDelete(DeleteBehavior.Restrict);
        }
    }
}