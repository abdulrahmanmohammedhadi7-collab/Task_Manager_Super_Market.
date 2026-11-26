using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class PromotionConfiguration : IEntityTypeConfiguration<Promotion>
    {
        public void Configure(EntityTypeBuilder<Promotion> builder)
        {

                builder.ToTable("Promotions");

                builder.HasKey(e => e.PromoId).HasName("PK__Promotio__33D334D098E2C429");

                builder.HasIndex(e => e.PromoName, "UQ_Promotions_PromoName").IsUnique();

                builder.HasIndex(e => new { e.StartDate, e.EndDate, e.Priority }, "IX_Promotions_Active_Dates")
                   .HasFilter("([IsActive]=(1))");

            builder.Property(e => e.PromoId).HasColumnName("PromoID");

                builder.Property(e => e.Priority).IsRequired();

                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.EndDate).HasPrecision(3);
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.PromoName).HasMaxLength(150);
                builder.Property(e => e.PromoTypeId).HasColumnName("PromoTypeID");
                builder.Property(e => e.StartDate).HasPrecision(3);
                builder.Property(e => e.TargetId).HasColumnName("TargetID");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.PromotionCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Promotions_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.PromotionDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Promotion__Deact__1975C517");

                builder.HasOne(d => d.PromoType).WithMany(p => p.Promotions)
                    .HasForeignKey(d => d.PromoTypeId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Promotion__Promo__12C8C788");

                builder.HasOne(d => d.Target).WithMany(p => p.Promotions)
                    .HasForeignKey(d => d.TargetId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Promotion__Targe__13BCEBC1");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.PromotionUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Promotions_UserModified");
            

        }
    }
}


