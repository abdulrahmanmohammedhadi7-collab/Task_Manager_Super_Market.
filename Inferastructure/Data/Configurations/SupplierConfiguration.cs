using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
    {
        public void Configure(EntityTypeBuilder<Supplier> builder)
        {
            
                builder.HasKey(e => e.SupplierId).HasName("PK__Supplier__4BE66694844CDDBB");

                builder.HasIndex(e => e.Name, "UQ_Supplier_Name").IsUnique();

                builder.HasIndex(e => e.Phone, "UQ__Supplier__5C7E359E5E2A270E").IsUnique();

                builder.Property(e => e.SupplierId).HasColumnName("SupplierID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.CurrentBalanceSar)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("CurrentBalanceSAR");
                builder.Property(e => e.CurrentBalanceYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("CurrentBalanceYER");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.Name).HasMaxLength(150);
                builder.Property(e => e.OpeningBalanceSar)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("OpeningBalanceSAR");
                builder.Property(e => e.OpeningBalanceYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("OpeningBalanceYER");
                builder.Property(e => e.Phone).HasMaxLength(9);

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.SupplierCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Supplier_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.SupplierDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Suppliers__Deact__51300E55");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.SupplierUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Supplier_UserModified");
           

        }
    }
}





