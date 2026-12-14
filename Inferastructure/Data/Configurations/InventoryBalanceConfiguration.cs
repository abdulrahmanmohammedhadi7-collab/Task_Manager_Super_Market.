
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class InventoryBalanceConfiguration : IEntityTypeConfiguration<InventoryBalance>
    {
        public void Configure(EntityTypeBuilder<InventoryBalance> builder)
        {

                builder.HasKey(e => new { e.LocationId, e.ProductId }).HasName("PK__Inventor__2CBE68190BB8BEEF");

                builder.HasIndex(e => e.LocationId, "IX_InventoryBalances_LocationID");

                builder.HasIndex(e => e.ProductId, "IX_InventoryBalances_ProductID");

                builder.Property(e => e.LocationId).HasColumnName("LocationID");
                builder.Property(e => e.ProductId).HasColumnName("ProductID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.Quantity).HasColumnType("decimal(18, 3)");

                builder.Property(e => e.RowVersion).IsRowVersion().IsConcurrencyToken();
                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.InventoryBalanceCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_InventoryBalances_CreatedBy");

                builder.HasOne(d => d.Location).WithMany(p => p.InventoryBalances)
                    .HasForeignKey(d => d.LocationId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Inventory__Locat__4CF5691D");

                builder.HasOne(d => d.Product).WithMany(p => p.InventoryBalances)
                    .HasForeignKey(d => d.ProductId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Inventory__Produ__4DE98D56");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.InventoryBalanceUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_InventoryBalances_UserModified");
            

        }
    }
}