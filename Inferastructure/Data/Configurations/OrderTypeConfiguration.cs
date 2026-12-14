using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class OrderTypeConfiguration : IEntityTypeConfiguration<OrderType>
    {
        public void Configure(EntityTypeBuilder<OrderType> builder)
        {
            
                builder.HasKey(e => e.OrderTypeId).HasName("PK__OrderTyp__23AC264CFCD90B43");

                builder.HasIndex(e => e.TypeName, "UQ__OrderTyp__D4E7DFA8F1C133AF").IsUnique();

                builder.ToTable("OrderTypes", tb =>tb.HasTrigger("TRG_ProtectSystem_OrderTypes"));

                builder.Property(e => e.OrderTypeId).HasColumnName("OrderTypeID");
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

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.OrderTypeCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_OrderType_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.OrderTypeDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__OrderType__Deact__0B5CAFEA");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.OrderTypeUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_OrderType_UserModified");
           

        }
    }
}