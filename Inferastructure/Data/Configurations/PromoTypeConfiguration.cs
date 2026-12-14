using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class PromoTypeConfiguration : IEntityTypeConfiguration<PromoType>
    {
        public void Configure(EntityTypeBuilder<PromoType> builder)
        {

                builder.ToTable("PromoTypes");

                builder.HasKey(e => e.PromoTypeId).HasName("PK__PromoTyp__817CDB0A48EB549D");

                builder.HasIndex(e => e.TypeName, "UQ_PromoTypes_TypeName").IsUnique();

                builder.ToTable("PromoTypes", tb =>tb.HasTrigger("TRG_ProtectSystemPromoTypes"));

                builder.Property(e => e.PromoTypeId).HasColumnName("PromoTypeID");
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
                builder.Property(e => e.TypeName).HasMaxLength(50);

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.PromoTypeCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PromoType_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.PromoTypeDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__PromoType__Deact__08B54D69");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.PromoTypeUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PromoType_UserModified");
           

        }
    }
}

