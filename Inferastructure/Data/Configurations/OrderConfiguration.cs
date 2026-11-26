using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Inferastructure.Data.Configurations
{
    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {

            builder.ToTable("Orders");

            builder.HasKey(e => e.OrderId).HasName("PK_Orders_OrderID");

            builder.HasIndex(e => new { e.CustomerId, e.OrderDate }, "IX_Orders_CustomerID_OrderDate").HasFilter("([CustomerID] IS NOT NULL)");

            builder.HasIndex(e => e.PeriodId, "IX_Orders_PeriodID");

            builder.HasIndex(e => e.ReceiptNumber, "UQ_Orders_ReceiptNumber").IsUnique();
        
            builder.HasIndex(o => o.IdempotencyKey).IsUnique().HasFilter("[IdempotencyKey] IS NOT NULL").HasDatabaseName("IX_Orders_IdempotencyKey");


            builder.Property(e => e.OrderId).HasColumnName("OrderID");
            builder.Property(e => e.ReceiptNumber).HasMaxLength(50);
            builder.Property(o => o.IdempotencyKey).IsRequired();
            builder.Property(e => e.OriginalOrderId).HasColumnName("OriginalOrderID");
            builder.Property(e => e.CustomerId).HasColumnName("CustomerID");
            builder.Property(e => e.PeriodId).HasColumnName("PeriodID");
            builder.Property(e => e.OrderTypeId).HasColumnName("OrderTypeID");
            builder.Property(e => e.OrderStatusId).HasColumnName("OrderStatusID");
            builder.Property(e => e.PaymentStatusId).HasColumnName("PaymentStatusID");
            builder.Property(e => e.OrderDate)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
            builder.Property(e => e.DiscountAmount).HasColumnType("decimal(18, 2)");
            builder.Property(e => e.TaxAmount).HasColumnType("decimal(18, 2)");
            builder.Property(e => e.TotalAmountYer)
                .HasColumnType("decimal(18, 2)")
                .HasColumnName("TotalAmountYER");
            builder.Property(o => o.TotalCostYER).HasColumnType("decimal(18,2)");
            builder.Property(e => e.IsActive).HasDefaultValue(true);

            builder.Property(x => x.Notes).HasColumnName("Notes").HasColumnType("nvarchar(max)")
                   .IsRequired(false);

            builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
            builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
            builder.Property(e => e.DeactivatedDate).HasPrecision(3);
            builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");

            builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.OrderCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Orders_CreatedBy");


            builder.HasOne(d => d.Customer).WithMany(p => p.Orders)
                    .HasForeignKey(d => d.CustomerId)
                    .HasConstraintName("FK__Orders__Customer__062DE679");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.OrderDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Orders__Deactiva__1758727B");

                builder.HasOne(d => d.OrderStatus).WithMany(p => p.Orders)
                    .HasForeignKey(d => d.OrderStatusId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Orders__OrderSta__09FE775D");

                builder.HasOne(d => d.OrderType).WithMany(p => p.Orders)
                    .HasForeignKey(d => d.OrderTypeId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Orders__OrderTyp__090A5324");

                builder.HasOne(d => d.OriginalOrder).WithMany(p => p.InverseOriginalOrder)
                    .HasForeignKey(d => d.OriginalOrderId)
                    .HasConstraintName("FK__Orders__Original__0539C240");

                builder.HasOne(d => d.PaymentStatus).WithMany(p => p.Orders)
                    .HasForeignKey(d => d.PaymentStatusId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Orders__PaymentS__0AF29B96");

                builder.HasOne(d => d.Period).WithMany(p => p.Orders)
                    .HasForeignKey(d => d.PeriodId)
                    .HasConstraintName("FK__Orders__PeriodID__08162EEB");


                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.OrderUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Orders_UserModified");
          
        }
    }
}