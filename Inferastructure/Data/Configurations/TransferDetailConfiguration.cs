using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class TransferDetailConfiguration : IEntityTypeConfiguration<TransferDetail>
    {
        public void Configure(EntityTypeBuilder<TransferDetail> builder)
        {

                builder.HasKey(e => e.TransferDetailId).HasName("PK__Transfer__F9BF690F933C8BA9");


                builder.HasIndex(e => e.TransferId, "IX_TransferDetails_TransferID");
                builder.HasIndex(e => e.UnitId, "IX_TransferDetails_UnitID");
                builder.HasIndex(e => new { e.TransferId, e.UnitId }, "UQ_TransferDetails_Transfer_Unit")
                .IsUnique()
                .HasFilter("([IsActive]=(1))");

            builder.Property(e => e.TransferDetailId).HasColumnName("TransferDetailID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");

                builder.Property(e => e.PiecesPerUnitSnapshot)
                      .HasColumnType("decimal(18, 3)")
                      .HasDefaultValue(1m);

                builder.Property(e => e.UnitCostSnapshot)
                   .HasColumnType("decimal(18, 4)")
                   .HasDefaultValue(0m);

                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.Quantity).HasColumnType("decimal(18, 3)");
                builder.Property(e => e.TransferId).HasColumnName("TransferID");
                builder.Property(e => e.UnitId).HasColumnName("UnitID");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.TransferDetailCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_TransferDetails_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.TransferDetailDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__TransferD__Deact__74CE504D");

                builder.HasOne(d => d.Transfer).WithMany(p => p.TransferDetails)
                    .HasForeignKey(d => d.TransferId)
                     .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__TransferD__Trans__6E2152BE");

                builder.HasOne(d => d.Unit).WithMany(p => p.TransferDetails)
                    .HasForeignKey(d => d.UnitId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__TransferD__UnitI__6F1576F7");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.TransferDetailUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_TransferDetails_UserModified");
           


        }
    }
}






