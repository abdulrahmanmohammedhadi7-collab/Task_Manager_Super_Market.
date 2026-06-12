using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {

          
                builder.HasKey(e => e.OrderId).HasName("PK__Orders__C3905BAF4B7C232B");

                builder.HasIndex(e => new { e.CustomerId, e.OrderDate }, "IX_Orders_CustomerID_OrderDate").HasFilter("([CustomerID] IS NOT NULL)");

                builder.HasIndex(e => e.PeriodId, "IX_Orders_PeriodID");

                builder.HasIndex(e => e.ReceiptNumber, "UQ__Orders__C08AFDABB30F96B8").IsUnique();

                builder.Property(e => e.OrderId).HasColumnName("OrderID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.CustomerId).HasColumnName("CustomerID");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.DebtCurrencyId)
                    .HasDefaultValue(1)
                    .HasColumnName("DebtCurrencyID");
                builder.Property(e => e.DiscountAmount).HasColumnType("decimal(18, 2)");
                builder.Property(e => e.ExchangeRateUsed).HasColumnType("decimal(18, 4)");
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.OrderDate)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.OrderStatusId).HasColumnName("OrderStatusID");
                builder.Property(e => e.OrderTypeId).HasColumnName("OrderTypeID");
                builder.Property(e => e.OriginalOrderId).HasColumnName("OriginalOrderID");
                builder.Property(e => e.PaymentStatusId).HasColumnName("PaymentStatusID");
                builder.Property(e => e.PeriodId).HasColumnName("PeriodID");
                builder.Property(e => e.ReceiptNumber).HasMaxLength(50);
                builder.Property(e => e.RemainingAmountYer)
                    .HasComputedColumnSql("(CONVERT([decimal](18,2),case when ([TenderedCashYER]+[TenderedCashSAR]*[ExchangeRateUsed])<[TotalAmountYER] then [TotalAmountYER]-([TenderedCashYER]+[TenderedCashSAR]*[ExchangeRateUsed]) else (0) end))", true)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("RemainingAmountYER");
                builder.Property(e => e.ReturnedChangeYer)
                    .HasComputedColumnSql("(CONVERT([decimal](18,2),case when ([TenderedCashYER]+[TenderedCashSAR]*[ExchangeRateUsed])>[TotalAmountYER] then ([TenderedCashYER]+[TenderedCashSAR]*[ExchangeRateUsed])-[TotalAmountYER] else (0) end))", true)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("ReturnedChangeYER");
                builder.Property(e => e.TaxAmount).HasColumnType("decimal(18, 2)");
                builder.Property(e => e.TenderedCashSar)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("TenderedCashSAR");
                builder.Property(e => e.TenderedCashYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("TenderedCashYER");
                builder.Property(e => e.TotalAmountYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("TotalAmountYER");
                builder.Property(e => e.TotalPaidYer)
                    .HasComputedColumnSql("(CONVERT([decimal](18,2),[TenderedCashYER]+[TenderedCashSAR]*[ExchangeRateUsed]))", true)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("TotalPaidYER");
                builder.Property(e => e.UserId).HasColumnName("UserID");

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

                builder.HasOne(d => d.DebtCurrency).WithMany(p => p.Orders)
                    .HasForeignKey(d => d.DebtCurrencyId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Orders__DebtCurr__0DCF0841");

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

                builder.HasOne(d => d.User).WithMany(p => p.OrderUsers)
                    .HasForeignKey(d => d.UserId)
                    .HasConstraintName("FK__Orders__UserID__07220AB2");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.OrderUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Orders_UserModified");
          
        }
    }
}