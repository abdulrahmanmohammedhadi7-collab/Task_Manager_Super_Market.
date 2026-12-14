using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class PaymentMethodConfiguration : IEntityTypeConfiguration<PaymentMethod>
    {
        public void Configure(EntityTypeBuilder<PaymentMethod> builder)
        {


                builder.HasKey(e => e.MethodId).HasName("PK__PaymentM__FC681FB16E018464");

                builder.HasIndex(e => e.MethodName, "UQ_MethodName").IsUnique();
                builder.ToTable("PaymentMethods", tb => tb.HasTrigger("TRG_ProtectSystemPaymentMethods"));


                builder.Property(e => e.MethodId).HasColumnName("MethodID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.IsSystem).IsRequired().HasDefaultValue(false);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.MethodName).HasMaxLength(50);
                builder.Property(e => e.RequiresReference).HasDefaultValue(false);

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.PaymentMethodCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PaymentMethod_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.PaymentMethodDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__PaymentMe__Deact__628FA481");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.PaymentMethodUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PaymentMethod_UserModified");
           

        }
    }
}