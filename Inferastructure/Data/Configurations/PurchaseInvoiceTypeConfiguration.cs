using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class PurchaseInvoiceTypeConfiguration : IEntityTypeConfiguration<PurchaseInvoiceType>
    {
        public void Configure(EntityTypeBuilder<PurchaseInvoiceType> builder)
        {
            
                builder.HasKey(e => e.InvoiceTypeId).HasName("PK__Purchase__BFD3969CD7D215AC");

                builder.HasIndex(e => e.TypeName, "UQ_PurchaseInvoiceTypes_TypeName").IsUnique();

                builder.HasIndex(e => e.TypeName, "UQ__Purchase__D4E7DFA839B4081E").IsUnique();

                builder.ToTable("PurchaseInvoiceTypes", tb =>tb.HasTrigger("TRG_ProtectSystem_PurchaseInvoiceTypes"));

                builder.Property(e => e.InvoiceTypeId).HasColumnName("InvoiceTypeID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.TypeName).HasMaxLength(50);

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.PurchaseInvoiceTypeCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_InvoiceType_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.PurchaseInvoiceTypeDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__PurchaseI__Deact__2DB1C7EE");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.PurchaseInvoiceTypeUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_InvoiceType_UserModified");
          
        }
    }
}




