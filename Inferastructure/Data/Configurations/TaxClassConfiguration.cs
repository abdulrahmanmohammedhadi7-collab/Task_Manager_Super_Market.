using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class TaxClassConfiguration : IEntityTypeConfiguration<TaxClass>
    {
        public void Configure(EntityTypeBuilder<TaxClass> builder)
        {
            
                builder.HasKey(e => e.TaxClassId).HasName("PK__TaxClass__DFEC5C7127A6D7A5");

                builder.HasIndex(e => e.ClassName, "UQ__TaxClass__F8BF561B93133C36").IsUnique();

                builder.Property(e => e.TaxClassId).HasColumnName("TaxClassID");
                builder.Property(e => e.ClassName).HasMaxLength(50);
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
            builder.Property(x => x.CalculationType).IsRequired().HasMaxLength(20);
            builder.Property(x => x.Description) .HasMaxLength(500);

            builder.Property(x => x.DefaultRate).IsRequired().HasPrecision(18, 4).HasDefaultValue(0);

            // 🌟 2. قيد الـ Check החדيد في הדاتابيز
            builder.ToTable(t => t.HasCheckConstraint("CK_TaxClass_CalcType", "([CalculationType] IN ('PERCENTAGE', 'FIXED', 'EXEMPT'))"));

            builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.TaxClassCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_TaxClass_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.TaxClassDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__TaxClasse__Deact__39237A9A");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.TaxClassUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_TaxClass_UserModified");
          
        }
    }
}






