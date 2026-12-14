
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class InventoryReasonConfiguration : IEntityTypeConfiguration<InventoryReason>
    {
        public void Configure(EntityTypeBuilder<InventoryReason> builder)
        {

                builder.HasKey(e => e.ReasonTypeId).HasName("PK__Inventor__B87FDA26321EF9EA");

                builder.HasIndex(e => e.Code, "UQ__Inventor__A25C5AA7E5015C48").IsUnique();

                builder.ToTable("InventoryReasons", tb =>tb.HasTrigger("TRG_ProtectSystemInventoryReasons"));

                builder.Property(e => e.ReasonTypeId).HasColumnName("ReasonTypeID");
                builder.Property(e => e.Code).HasMaxLength(50);
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(r => r.IsSalesReturnAllowed).IsRequired().HasDefaultValue(false);
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.Description).HasMaxLength(100);
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.IsSystem).IsRequired().HasDefaultValue(false);
                builder.Property(e => e.IsPurchaseReturnAllowed).HasDefaultValue(false);
                builder.Property(x => x.IsAdjustmentAllowed)
                       .IsRequired()
                       .HasDefaultValue(false);

            builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.InventoryReasonCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_InventoryReason_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.InventoryReasonDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Inventory__Deact__00DF2177");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.InventoryReasonUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_InventoryReason_UserModified");
          


        }
    }
}