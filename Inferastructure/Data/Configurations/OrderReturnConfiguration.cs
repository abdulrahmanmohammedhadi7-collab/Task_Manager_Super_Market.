using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class OrderReturnConfiguration : IEntityTypeConfiguration<OrderReturn>
    {
        public void Configure(EntityTypeBuilder<OrderReturn> builder)
        {

                builder.ToTable("OrderReturns");
                builder.HasKey(e => e.ReturnId).HasName("PK__OrderRet__F445E988E9CF2A90");

               builder.HasIndex(e => e.ReturnNumber).IsUnique().HasDatabaseName("UQ_OrderReturns_ReturnNumber");

               builder.HasIndex(e => e.IdempotencyKey).IsUnique().HasDatabaseName("IX_OrderReturns_IdempotencyKey");
               builder.HasIndex(e => e.OrderId, "IX_OrderReturns_OrderID");

                builder.HasIndex(e => e.PeriodId, "IX_OrderReturns_PeriodID");

                builder.Property(e => e.ReturnId).HasColumnName("ReturnID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
            builder.Property(r => r.RoundingAdjustmentYer).HasColumnName("RoundingAdjustmentYER").HasColumnType("decimal(18,2)").IsRequired().HasDefaultValue(0m);
            builder.Property(e => e.ReturnNumber).IsRequired().HasMaxLength(50);
                builder.Property(e => e.RefundStatusId).HasColumnName("RefundStatusID");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.IdempotencyKey).IsRequired();
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSDATETIME()");
                builder.Property(e => e.OrderId).HasColumnName("OrderID");
                builder.Property(e => e.PeriodId).HasColumnName("PeriodID");
                builder.Property(e => e.ReturnDate)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.TotalRefundAmount).HasColumnType("decimal(18, 2)");

                builder.HasOne(e => e.RefundStatus)
                    .WithMany()
                    .HasForeignKey(e => e.RefundStatusId)
                    .OnDelete(DeleteBehavior.Restrict);

                builder.HasOne(e => e.CreatedByUser)
                   .WithMany()
                   .HasForeignKey(e => e.CreatedBy)
                   .OnDelete(DeleteBehavior.Restrict);

                builder.HasOne(e => e.UserModifiedByUser)
                       .WithMany()
                       .HasForeignKey(e => e.UserModified)
                       .OnDelete(DeleteBehavior.Restrict);

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.OrderReturnDeactivatedByUsers)
                     .HasForeignKey(d => d.DeactivatedByUserId)
                     .HasConstraintName("FK__OrderRetu__Deact__02284B6B");

                builder.HasOne(d => d.Order).WithMany(p => p.OrderReturns)
                    .HasForeignKey(d => d.OrderId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__OrderRetu__Order__7993056A");

                builder.HasOne(d => d.Period).WithMany(p => p.OrderReturns)
                    .HasForeignKey(d => d.PeriodId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__OrderRetu__Perio__7B7B4DDC");

              
        

        }
    }
}