using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class ProductUnitConfiguration : IEntityTypeConfiguration<ProductUnit>
    {
        public void Configure(EntityTypeBuilder<ProductUnit> builder)
        {
                builder.HasKey(e => e.UnitId).HasName("PK__ProductU__44F5EC95274F956B");

                builder.HasIndex(e => e.Barcode, "UQ_ProductUnits_Barcode")
                    .IsUnique()
                    .HasFilter("([IsActive]=(1))");

                builder.Property(e => e.UnitId).HasColumnName("UnitID");
                builder.Property(e => e.Barcode).HasMaxLength(50);
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.CurrencyId).HasColumnName("CurrencyID");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.PiecesPerUnit).HasColumnType("decimal(18, 3)");
                builder.Property(e => e.ProductId).HasColumnName("ProductID");
                builder.Property(e => e.SalePrice).HasColumnType("decimal(18, 4)");
                builder.Property(e => e.UnitName).HasMaxLength(50);

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.ProductUnitCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_ProductUnits_CreatedBy");

                builder.HasOne(d => d.Currency).WithMany(p => p.ProductUnits)
                    .HasForeignKey(d => d.CurrencyId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Currency_Units");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.ProductUnitDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__ProductUn__Deact__46486B8E");

                builder.HasOne(d => d.Product).WithMany(p => p.ProductUnits)
                    .HasForeignKey(d => d.ProductId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Product_Units");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.ProductUnitUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_ProductUnits_UserModified");

        }
    }
}

