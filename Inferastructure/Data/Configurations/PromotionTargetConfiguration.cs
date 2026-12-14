using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class PromotionTargetConfiguration : IEntityTypeConfiguration<PromotionTarget>
    {
        public void Configure(EntityTypeBuilder<PromotionTarget> builder)
        {

            
                builder.HasKey(e => e.TargetId).HasName("PK__Promotio__2B1F0FB625F99F2D");

                builder.HasIndex(e => e.TargetName, "UQ_PromotionTargets_TargetName").IsUnique();

                builder.ToTable("PromotionTargets", tb =>tb.HasTrigger("TRG_ProtectSystemPromotionTargets"));

                builder.Property(e => e.TargetId).HasColumnName("TargetID");

                builder.Property(e => e.IsSystem).IsRequired().HasDefaultValue(false);
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.TargetName).HasMaxLength(50);

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.PromotionTargetCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PromotionTargets_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.PromotionTargetDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Promotion__Deact__14270015");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.PromotionTargetUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PromotionTargets_UserModified");
           

        }
    }
}


