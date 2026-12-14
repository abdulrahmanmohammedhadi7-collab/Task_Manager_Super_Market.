using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class OrderStatusConfiguration : IEntityTypeConfiguration<OrderStatus>
    {
        public void Configure(EntityTypeBuilder<OrderStatus> builder)
        {


           
                builder.HasKey(e => e.OrderStatusId).HasName("PK__OrderSta__BC674F4143D52C94");

                builder.HasIndex(e => e.StatusName, "UQ__OrderSta__05E7698A8B17E104").IsUnique();

                builder.ToTable("OrderStatuses", tb =>tb.HasTrigger("TRG_ProtectSystem_OrderStatuses"));


                builder.Property(e => e.OrderStatusId).HasColumnName("OrderStatusID");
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

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.OrderStatusCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_OrderStatus_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.OrderStatusDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__OrderStat__Deact__16CE6296");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.OrderStatusUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_OrderStatus_UserModified");



        }
    }
}