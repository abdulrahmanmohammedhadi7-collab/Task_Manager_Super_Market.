using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class TaxRateHistoryConfiguration : IEntityTypeConfiguration<TaxRateHistory>
    {
        public void Configure(EntityTypeBuilder<TaxRateHistory> builder)
        {

           
                builder.HasKey(e => e.TaxRateId).HasName("PK__TaxRateH__B114CEE143DE252C");

                builder.ToTable("TaxRateHistory");

            builder.HasIndex(e => e.TaxClassId, "UIX_OneActiveRatePerClass")
                .IsUnique()
                .HasFilter("([IsCurrent]=(1) AND [IsActive]=(1))");

                builder.Property(e => e.TaxRateId).HasColumnName("TaxRateID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.EffectiveDate)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.IsActive).HasDefaultValue(true).IsRequired(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.RatePercentage).HasColumnType("decimal(5, 2)");
                builder.Property(e => e.TaxClassId).HasColumnName("TaxClassID");
                builder.Property(x => x.EndDate).IsRequired(false);
                builder.Property(x => x.IsCurrent).IsRequired().HasDefaultValue(true);

            builder.HasIndex(x => x.TaxClassId).HasDatabaseName("UIX_OneActiveRatePerClass").IsUnique().HasFilter("[IsCurrent] = 1 AND [IsActive] = 1");

            builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.TaxRateHistoryCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_TaxRate_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.TaxRateHistoryDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__TaxRateHi__Deact__5D60DB10");

                builder.HasOne(d => d.TaxClass).WithOne(p => p.TaxRateHistory)
                    .HasForeignKey<TaxRateHistory>(d => d.TaxClassId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__TaxRateHi__TaxCl__56B3DD81");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.TaxRateHistoryUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_TaxRate_UserModified");
           
        }
    }
}






