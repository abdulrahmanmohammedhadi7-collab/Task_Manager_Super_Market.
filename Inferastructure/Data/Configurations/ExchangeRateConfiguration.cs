using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class ExchangeRateConfiguration : IEntityTypeConfiguration<ExchangeRate>
    {
        public void Configure(EntityTypeBuilder<ExchangeRate> builder)
        {
           
                builder.HasKey(e => e.RateId).HasName("PK__Exchange__58A7CCBC40F4F9EE");

                builder.HasIndex(e => e.CurrencyId, "IX_ExchangeRates_Current").HasFilter("([IsCurrent]=(1))");

                builder.HasIndex(e => e.CurrencyId, "UIX_OneCurrentRatePerCurrency")
                    .IsUnique()
                    .HasFilter("([IsCurrent]=(1))");

                builder.Property(e => e.RateId).HasColumnName("RateID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.CurrencyId).HasColumnName("CurrencyID");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.EffectiveDate)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.IsCurrent).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.RateToLocal).HasColumnType("decimal(18, 4)");
                builder.Property(e => e.UserId).HasColumnName("UserID");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.ExchangeRateCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_ExchangeRates_CreatedBy");

                builder.HasOne(d => d.Currency).WithOne(p => p.ExchangeRate)
                    .HasForeignKey<ExchangeRate>(d => d.CurrencyId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__ExchangeR__Curre__7720AD13");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.ExchangeRateDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__ExchangeR__Deact__7FB5F314");

                builder.HasOne(d => d.User).WithMany(p => p.ExchangeRateUsers)
                    .HasForeignKey(d => d.UserId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__ExchangeR__UserI__7814D14C");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.ExchangeRateUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_ExchangeRates_UserModified");
           

        }
    }
}