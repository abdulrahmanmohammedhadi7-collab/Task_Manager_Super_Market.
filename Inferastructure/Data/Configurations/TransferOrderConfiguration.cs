using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class TransferOrderConfiguration : IEntityTypeConfiguration<TransferOrder>
    {
        public void Configure(EntityTypeBuilder<TransferOrder> builder)
        {


                builder.HasKey(e => e.TransferId).HasName("PK__Transfer__95490171B076AD92");

                builder.HasIndex(e => e.TransferNumber, "UQ_TransferOrders_TransferNumber")
                   .IsUnique();

                builder.HasIndex(e => e.IdempotencyKey, "IX_TransferOrders_IdempotencyKey")
                   .IsUnique();

                builder.HasIndex(e => e.TransferDate, "IX_TransferOrders_TransferDate")
                   .IsDescending();

                builder.HasIndex(e => e.FromLocationId, "IX_TransferOrders_FromLocationID");

                builder.HasIndex(e => e.ToLocationId, "IX_TransferOrders_ToLocationID");

                builder.Property(e => e.TransferId).HasColumnName("TransferID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.FromLocationId).HasColumnName("FromLocationID");
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.ToLocationId).HasColumnName("ToLocationID");
                builder.Property(e => e.TransferDate)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");

                builder.Property(e => e.TransferNumber)
                       .HasMaxLength(50)
                       .IsRequired();

                builder.Property(e => e.IdempotencyKey)
                       .IsRequired();

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.TransferOrderCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_TransferOrders_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.TransferOrderDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__TransferO__Deact__3F6663D5");

                builder.HasOne(d => d.FromLocation).WithMany(p => p.TransferOrderFromLocations)
                    .HasForeignKey(d => d.FromLocationId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__TransferO__FromL__36D11DD4");

                builder.HasOne(d => d.ToLocation).WithMany(p => p.TransferOrderToLocations)
                    .HasForeignKey(d => d.ToLocationId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__TransferO__ToLoc__37C5420D");


                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.TransferOrderUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_TransferOrders_UserModified");



        }
    }
}






