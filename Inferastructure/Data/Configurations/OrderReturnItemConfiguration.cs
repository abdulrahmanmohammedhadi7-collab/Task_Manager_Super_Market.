using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class OrderReturnItemConfiguration : IEntityTypeConfiguration<OrderReturnItem>
    {
        public void Configure(EntityTypeBuilder<OrderReturnItem> builder)
        {

                builder.ToTable("OrderReturnItems");
                builder.HasKey(e => e.ReturnItemId).HasName("PK__OrderRet__8D87CD1AFAB1F35D");


                builder.HasIndex(e => new { e.ReturnId, e.OrderDetailId })
                    .IsUnique()
                    .HasDatabaseName("UQ_OrderReturnItems_Return_OrderDetail")
                    .HasFilter("[IsActive] = 1");

                builder.HasIndex(e => e.OrderDetailId)
                     .HasDatabaseName("IX_OrderReturnItems_OrderDetailID")
                     .HasFilter("[IsActive] = 1");

                builder.Property(e => e.ReturnItemId).HasColumnName("ReturnItemID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");

                builder.Property(e => e.DamagedQuantity).HasColumnType("decimal(18, 3)").HasDefaultValue(0).IsRequired();
                    builder.Property(e => e.SubTotalRefundYer).HasColumnName("SubTotalRefundYER").HasColumnType("decimal(18, 2)");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.OrderDetailId).HasColumnName("OrderDetailID");
                builder.Property(e => e.QuantityReturned).HasColumnType("decimal(18, 3)");
                builder.Property(e => e.ReasonTypeId).HasColumnName("ReasonTypeID");
                builder.Property(e => e.ReturnId).HasColumnName("ReturnID");
                builder.Property(e => e.ReturnPrice).HasColumnType("decimal(18, 2)");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.OrderReturnItemCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_OrderReturnItems_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.OrderReturnItemDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__OrderRetu__Deact__38845C1C");

                builder.HasOne(d => d.OrderDetail).WithMany(p => p.OrderReturnItems)
                    .HasForeignKey(d => d.OrderDetailId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__OrderRetu__Order__31D75E8D");

                builder.HasOne(d => d.ReasonType).WithMany(p => p.OrderReturnItems)
                    .HasForeignKey(d => d.ReasonTypeId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__OrderRetu__Reaso__32CB82C6");

                builder.HasOne(d => d.Return).WithMany(p => p.OrderReturnItems)
                    .HasForeignKey(d => d.ReturnId)
                    .HasConstraintName("FK__OrderRetu__Retur__30E33A54");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.OrderReturnItemUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_OrderReturnItems_UserModified");
        


        }
    }
}