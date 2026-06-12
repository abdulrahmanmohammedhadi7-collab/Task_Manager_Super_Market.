
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class InventoryLogConfiguration : IEntityTypeConfiguration<InventoryLog>
    {
        public void Configure(EntityTypeBuilder<InventoryLog> builder)
        {

                builder.HasKey(e => e.LogId).HasName("PK__Inventor__5E5499A88F88E547");

                builder.ToTable(tb =>
                {
                    tb.HasTrigger("TRG_PreventUpdateDeleteInventoryLog");
                    tb.HasTrigger("TRG_UpdateInventoryBalance");
                });

                builder.HasIndex(e => e.UnitId, "IX_InventoryLogs_UnitID");

                builder.HasIndex(e => new { e.UnitId, e.LogDate }, "IX_InventoryLogs_UnitID_Date").IsDescending(false, true);

                builder.Property(e => e.LogId).HasColumnName("LogID");
                builder.Property(e => e.BalanceAfterChange).HasColumnType("decimal(18, 3)");
                builder.Property(e => e.ChangeQuantity).HasColumnType("decimal(18, 3)");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.LocationId)
                    .HasDefaultValue(1)
                    .HasColumnName("LocationID");
                builder.Property(e => e.LogDate)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.OrderId).HasColumnName("OrderID");
                builder.Property(e => e.PurchaseInvoiceId).HasColumnName("PurchaseInvoiceID");
                builder.Property(e => e.PurchaseReturnId).HasColumnName("PurchaseReturnID");
                builder.Property(e => e.ReasonTypeId).HasColumnName("ReasonTypeID");
                builder.Property(e => e.ReturnId).HasColumnName("ReturnID");
                builder.Property(e => e.TransferId).HasColumnName("TransferID");
                builder.Property(e => e.UnitId).HasColumnName("UnitID");
                builder.Property(e => e.UserId).HasColumnName("UserID");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.InventoryLogCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_InventoryLogs_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.InventoryLogDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Inventory__Deact__5BCD9859");

                builder.HasOne(d => d.Location).WithMany(p => p.InventoryLogs)
                    .HasForeignKey(d => d.LocationId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_InventoryLogs_Location");

                builder.HasOne(d => d.Order).WithMany(p => p.InventoryLogs)
                    .HasForeignKey(d => d.OrderId)
                    .HasConstraintName("FK__Inventory__Order__4E739D3B");

                builder.HasOne(d => d.PurchaseInvoice).WithMany(p => p.InventoryLogs)
                    .HasForeignKey(d => d.PurchaseInvoiceId)
                    .HasConstraintName("FK__Inventory__Purch__505BE5AD");

                builder.HasOne(d => d.PurchaseReturn).WithMany(p => p.InventoryLogs)
                    .HasForeignKey(d => d.PurchaseReturnId)
                    .HasConstraintName("FK__Inventory__Purch__515009E6");

                builder.HasOne(d => d.ReasonType).WithMany(p => p.InventoryLogs)
                    .HasForeignKey(d => d.ReasonTypeId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Inventory__Reaso__55209ACA");

                builder.HasOne(d => d.Return).WithMany(p => p.InventoryLogs)
                    .HasForeignKey(d => d.ReturnId)
                    .HasConstraintName("FK__Inventory__Retur__4F67C174");

                builder.HasOne(d => d.Transfer).WithMany(p => p.InventoryLogs)
                    .HasForeignKey(d => d.TransferId)
                    .HasConstraintName("FK__Inventory__Trans__52442E1F");

                builder.HasOne(d => d.Unit).WithMany(p => p.InventoryLogs)
                    .HasForeignKey(d => d.UnitId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Inventory__UnitI__4C8B54C9");

                builder.HasOne(d => d.User).WithMany(p => p.InventoryLogUsers)
                    .HasForeignKey(d => d.UserId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Inventory__UserI__4D7F7902");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.InventoryLogUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_InventoryLogs_UserModified");
           

        }
    }
}