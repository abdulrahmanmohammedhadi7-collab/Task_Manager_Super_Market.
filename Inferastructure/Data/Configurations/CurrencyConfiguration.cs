using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class CurrencyConfiguration : IEntityTypeConfiguration<Currency>
    {
        public void Configure(EntityTypeBuilder<Currency> builder)
        {
            
                builder.HasKey(e => e.CurrencyId).HasName("PK__Currenci__14470B1027F4A54D");

                builder.HasIndex(e => e.IsBase, "UIX_OnlyOneBaseCurrency")
                    .IsUnique()
                    .HasFilter("([IsBase]=(1))");

                builder.HasIndex(e => e.CurrencyCode, "UQ_CurrencyCode").IsUnique();

                builder.HasIndex(e => e.CurrencyName, "UQ_CurrencyName").IsUnique();

                builder.Property(e => e.CurrencyId).HasColumnName("CurrencyID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.CurrencyCode).HasMaxLength(3);
                builder.Property(e => e.CurrencyName).HasMaxLength(50);
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.IsBase).IsRequired().HasDefaultValue(false);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.Symbol).HasMaxLength(5).IsRequired(false); ;

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.CurrencyCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Currency_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.CurrencyDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Currencie__Deact__6FE99F9F");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.CurrencyUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Currency_UserModified");
          

        }
    }
}