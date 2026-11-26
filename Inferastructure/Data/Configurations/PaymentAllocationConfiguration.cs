using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations
{
    public class PaymentAllocationConfiguration : IEntityTypeConfiguration<PaymentAllocation>
    {
        public void Configure(EntityTypeBuilder<PaymentAllocation> builder)
        {

            builder.ToTable("PaymentAllocations");
            builder.HasKey(e => e.AllocationID);


            builder.HasIndex(e => e.TransactionID).HasDatabaseName("IX_PaymentAllocations_TransactionID");

            builder.HasIndex(e => e.PaymentBatchID).HasDatabaseName("IX_PaymentAllocations_PaymentBatchID");

            builder.HasIndex(e => e.OrderID).HasDatabaseName("IX_PaymentAllocations_OrderID").HasFilter("[OrderID] IS NOT NULL");

            builder.HasIndex(e => e.PurchaseInvoiceID).HasDatabaseName("IX_PaymentAllocations_PurchaseInvoiceID").HasFilter("[PurchaseInvoiceID] IS NOT NULL");

            builder.HasIndex(e => e.AllocationID).HasDatabaseName("PK_PaymentAllocations_AllocationID");

            builder.HasIndex(e => e.OpeningBalanceID).HasDatabaseName("IX_PaymentAllocations_OpeningBalanceID").HasFilter("[OpeningBalanceID] IS NOT NULL");

            builder.Property(e => e.TransactionID).HasColumnName("TransactionID");
            builder.Property(e => e.PaymentBatchID).HasColumnName("PaymentBatchID");
            builder.Property(e => e.OrderID).HasColumnName("OrderID");
            builder.Property(e => e.PurchaseInvoiceID).HasColumnName("PurchaseInvoiceID");
            builder.Property(e => e.AllocatedAmount).HasColumnType("decimal(18,2)").IsRequired();
            builder.Property(e => e.AllocationDate).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSDATETIME()").IsRequired();
            builder.Property(e => e.Notes).IsRequired(false);
            builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);

            builder.Property(e => e.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSDATETIME()")
                .IsRequired();

            builder.Property(e => e.LastModified).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSDATETIME()")
                .IsRequired();

            builder.Property(e => e.DeactivatedDate).HasColumnType("datetime2(3)")
                .IsRequired(false);

            // ==========================================
            // 5. العلاقات (Foreign Keys) - منع الحذف العشوائي
            // ==========================================
            // الربط بجدول الصندوق (الخزينة)
            builder.HasOne(e => e.CashTransaction)
                .WithMany(c => c.PaymentAllocations)
                .HasForeignKey(e => e.TransactionID)
                .OnDelete(DeleteBehavior.Restrict);

            // الربط بجدول حزم الدفع
            builder.HasOne(e => e.PaymentBatch)
                .WithMany(b => b.PaymentAllocations)
                .HasForeignKey(e => e.PaymentBatchID)
                .OnDelete(DeleteBehavior.Restrict);

            // الربط بجدول المبيعات
            builder.HasOne(e => e.Order)
                .WithMany(o => o.PaymentAllocations)
                .HasForeignKey(e => e.OrderID)
                .OnDelete(DeleteBehavior.Restrict);

            // علاقات المستخدمين للـ Audit
            builder.HasOne(e => e.CreatedByUser)
                .WithMany()
                .HasForeignKey(e => e.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(e => e.UserModifiedByUser)
                .WithMany()
                .HasForeignKey(e => e.UserModified)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(e => e.DeactivatedByUser)
                .WithMany()
                .HasForeignKey(e => e.DeactivatedByUserID)
                .OnDelete(DeleteBehavior.Restrict);

            // العلاقة مع جدول الأرصدة الافتتاحية
            builder.HasOne(e => e.OpeningBalance)
                   .WithMany()
                   .HasForeignKey(e => e.OpeningBalanceID)
                   .OnDelete(DeleteBehavior.Restrict);


        }
    }
}