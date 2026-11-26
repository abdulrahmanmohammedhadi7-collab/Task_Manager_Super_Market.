using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class PromotionRuleConfiguration : IEntityTypeConfiguration<PromotionRule>
    {
        public void Configure(EntityTypeBuilder<PromotionRule> builder)
        {
            
                builder.HasKey(e => e.RuleId).HasName("PK__Promotio__110458C2C713987C");

            builder.HasIndex(e => new { e.PromoId, e.ThresholdValue }).IsUnique().HasDatabaseName("UQ_PromotionRules_Threshold").HasFilter("[IsActive] = 1");

            builder.Property(e => e.RuleId).HasColumnName("RuleID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.PromoId).HasColumnName("PromoID");
                builder.Property(e => e.RewardValue).HasColumnType("decimal(18, 2)");
                builder.Property(e => e.ThresholdValue).HasColumnType("decimal(18, 2)");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.PromotionRuleCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PromotionRules_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.PromotionRuleDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Promotion__Deact__38EE7070");

                builder.HasOne(d => d.Promo).WithMany(p => p.PromotionRules)
                    .HasForeignKey(d => d.PromoId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Promotion__Promo__314D4EA8");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.PromotionRuleUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PromotionRules_UserModified");


        }
    }
}


