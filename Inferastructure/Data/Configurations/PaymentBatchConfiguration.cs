using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations
{
    public class PaymentBatchConfiguration : IEntityTypeConfiguration<PaymentBatch>
    {
        public void Configure(EntityTypeBuilder<PaymentBatch> builder)
        {

            builder.ToTable("PaymentBatches");
            builder.HasKey(e => e.PaymentBatchID);


            builder.HasIndex(e => e.CustomerID).HasDatabaseName("IX_PaymentBatches_CustomerID")
                .HasFilter("[CustomerID] IS NOT NULL");

            builder.HasIndex(e => e.BatchDate)
                .HasDatabaseName("IX_PaymentBatches_Date");

            builder.HasIndex(e => e.PaymentBatchID)
            .HasDatabaseName("PK_PaymentBatches_PaymentBatchID");

            builder.HasIndex(e => e.IdempotencyKey)
                 .IsUnique()
                 .HasDatabaseName("IX_PaymentBatches_IdempotencyKey")
                 .HasFilter("[IdempotencyKey] IS NOT NULL");


            builder.Property(e => e.PeriodID).HasColumnName("PeriodID");
            builder.Property(pb => pb.IdempotencyKey).HasColumnType("uniqueidentifier").IsRequired(false);
            builder.Property(e => e.CustomerID).HasColumnName("CustomerID");
            builder.Property(e => e.SupplierId).HasColumnName("SupplierId");
            builder.Property(e => e.BatchType).IsRequired().HasMaxLength(20);
            builder.Property(e => e.Notes).IsRequired(false);
            builder.Property(e => e.IsActive).IsRequired();
            builder.Property(e => e.BatchDate).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSDATETIME()")
                .IsRequired();

            builder.Property(e => e.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSDATETIME()")
                .IsRequired();

            builder.Property(e => e.LastModified).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSDATETIME()")
                .IsRequired();

            builder.Property(e => e.DeactivatedDate).HasColumnType("datetime2(3)")
                .IsRequired(false);


            // ==========================================
            // 5. العلاقات (Foreign Keys) 
            // ==========================================
            builder.HasOne(e => e.Period)
               .WithMany(p => p.PaymentBatches)
                .HasForeignKey(e => e.PeriodID)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(e => e.Customer)
                .WithMany() // أو WithMany(c => c.PaymentBatches)
                .HasForeignKey(e => e.CustomerID)
                .OnDelete(DeleteBehavior.Restrict);

            // علاقات הـ Audit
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

            builder.HasOne(x => x.Supplier)
                .WithMany()
                .HasForeignKey(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_PaymentBatches_Supplier");


        }
    }
}