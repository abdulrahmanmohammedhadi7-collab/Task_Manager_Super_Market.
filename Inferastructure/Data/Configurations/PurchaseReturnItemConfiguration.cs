using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class PurchaseReturnItemConfiguration : IEntityTypeConfiguration<PurchaseReturnItem>
    {
        public void Configure(EntityTypeBuilder<PurchaseReturnItem> builder)
        {

            
                builder.HasKey(e => e.PurchaseReturnItemId).HasName("PK__Purchase__FF6471095475AFF9");

                builder.ToTable(tb => tb.HasTrigger("TRG_ValidatePurchaseReturnItems"));


                builder.HasIndex(e => e.PurchaseReturnId, "IX_PurchaseReturnItems_ReturnID");
                builder.HasIndex(e => e.DetailId, "IX_PurchaseReturnItems_DetailID")
                  .IncludeProperties(e => e.QuantityReturned)
                  .HasFilter("([IsActive]=(1))");
                builder.HasIndex(e => new { e.PurchaseReturnId, e.DetailId }, "UQ_PurchaseReturnItems_Return_Detail")
                   .IsUnique()
                   .HasFilter("([IsActive]=(1))");

                builder.Property(e => e.PurchaseReturnItemId).HasColumnName("PurchaseReturnItemID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.DetailId).HasColumnName("DetailID");
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");

                builder.Property(e => e.ReturnPrice).HasColumnType("decimal(18, 4)");
                builder.Property(e => e.PiecesPerUnitSnapshot).HasColumnType("decimal(18, 3)").HasDefaultValue(1m);
                builder.Property(e => e.SubTotalRefundOriginal).HasColumnType("decimal(18, 2)").HasDefaultValue(0m);
                builder.Property(e => e.SubTotalRefundYer).HasColumnName("SubTotalRefundYER").HasColumnType("decimal(18, 2)").HasDefaultValue(0m);
                builder.Property(e => e.PurchaseReturnId).HasColumnName("PurchaseReturnID");
                builder.Property(e => e.QuantityReturned).HasColumnType("decimal(18, 3)");
                builder.Property(e => e.ReasonTypeId).HasColumnName("ReasonTypeID");
                builder.Property(e => e.ReturnPrice).HasColumnType("decimal(18, 2)");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.PurchaseReturnItemCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PurchaseReturnItems_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.PurchaseReturnItemDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__PurchaseR__Deact__46D27B73");

                builder.HasOne(d => d.Detail).WithMany(p => p.PurchaseReturnItems)
                    .HasForeignKey(d => d.DetailId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__PurchaseR__Detai__40257DE4");

                builder.HasOne(d => d.PurchaseReturn).WithMany(p => p.PurchaseReturnItems)
                    .HasForeignKey(d => d.PurchaseReturnId)
                    .HasConstraintName("FK__PurchaseR__Purch__3F3159AB");


                builder.HasOne(d => d.ReasonType).WithMany(p => p.PurchaseReturnItems)
                    .HasForeignKey(d => d.ReasonTypeId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__PurchaseR__Reaso__4119A21D");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.PurchaseReturnItemUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PurchaseReturnItems_UserModified");

        }
    }
}




