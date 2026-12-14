using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class PaymentStatusConfiguration : IEntityTypeConfiguration<PaymentStatus>
    {
        public void Configure(EntityTypeBuilder<PaymentStatus> builder)
        {

                builder.HasKey(e => e.PaymentStatusId).HasName("PK__PaymentS__34F8AC1F879651E0");

                builder.HasIndex(e => e.StatusName, "UQ__PaymentS__05E7698A0B6CAB0F").IsUnique();
                builder.ToTable("PaymentStatuses", tb =>tb.HasTrigger("TRG_ProtectSystem_PaymentStatuses"));

                builder.Property(e => e.PaymentStatusId).HasColumnName("PaymentStatusID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.StatusName).HasMaxLength(50);

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.PaymentStatusCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PaymentStatus_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.PaymentStatusDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__PaymentSt__Deact__22401542");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.PaymentStatusUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PaymentStatus_UserModified");
         
        }
    }
}
