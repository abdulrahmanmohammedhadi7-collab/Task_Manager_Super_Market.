using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class ProductConfiguration : IEntityTypeConfiguration<Product>
    {
        public void Configure(EntityTypeBuilder<Product> builder)
        {

                builder.HasKey(e => e.ProductId).HasName("PK__Products__B40CC6EDE2B03415");

                builder.HasIndex(e => e.CategoryId, "IX_Products_Active").HasFilter("([IsActive]=(1))");

                builder.HasIndex(e => new { e.Name, e.SupplierId }, "UQ_ProductName_Supplier_NotNull")
                    .IsUnique()
                    .HasFilter("([SupplierID] IS NOT NULL)");

                builder.HasIndex(e => e.Name, "UQ_ProductName_Supplier_Null")
                    .IsUnique()
                    .HasFilter("([SupplierID] IS NULL)");

                builder.Property(e => e.ProductId).HasColumnName("ProductID");
                builder.Property(e => e.BaseCurrencyId)
                    .HasDefaultValue(1)
                    .HasColumnName("BaseCurrencyID");
                builder.Property(e => e.CategoryId).IsRequired().HasColumnName("CategoryID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.IsReturnable).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.MinStockLevel)
                    .HasDefaultValue(5m)
                    .HasColumnType("decimal(18, 3)");
                builder.Property(e => e.Name).HasMaxLength(200);
                builder.Property(e => e.SupplierId).HasColumnName("SupplierID");
                builder.Property(e => e.TaxClassId)
                    .HasDefaultValue(1)
                    .HasColumnName("TaxClassID");

                builder.HasOne(d => d.BaseCurrency).WithMany(p => p.Products)
                    .HasForeignKey(d => d.BaseCurrencyId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Products__BaseCu__220B0B18");

                builder.HasOne(d => d.Category).WithMany(p => p.Products)
                    .HasForeignKey(d => d.CategoryId)
                    .HasConstraintName("FK__Products__Catego__1F2E9E6D");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.ProductCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Products_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.ProductDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Products__Deacti__2C88998B");

                builder.HasOne(d => d.Supplier).WithMany(p => p.Products)
                    .HasForeignKey(d => d.SupplierId)
                    .HasConstraintName("FK__Products__Suppli__2022C2A6");

                builder.HasOne(d => d.TaxClass).WithMany(p => p.Products)
                    .HasForeignKey(d => d.TaxClassId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Products__TaxCla__23F3538A");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.ProductUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Products_UserModified");
            
        }
    }
}

