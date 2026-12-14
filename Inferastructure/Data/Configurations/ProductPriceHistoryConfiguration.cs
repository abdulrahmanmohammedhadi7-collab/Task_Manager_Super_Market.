using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class ProductPriceHistoryConfiguration : IEntityTypeConfiguration<ProductPriceHistory>
    {
        public void Configure(EntityTypeBuilder<ProductPriceHistory> builder)
        {


                builder.HasKey(e => e.HistoryId).HasName("PK__ProductP__4D7B4ADD1051AD28");

                builder.ToTable("ProductPriceHistory");

                builder.HasIndex(e => e.UnitId, "UQ_PriceHistory_Current")
                    .IsUnique()
                    .HasFilter("([IsCurrent]=(1))");

                builder.Property(e => e.HistoryId).HasColumnName("HistoryID");
                builder.Property(e => e.ChangeDate)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.EffectiveCost).HasColumnType("decimal(18, 4)");
                builder.Property(e => e.EffectivePrice).HasColumnType("decimal(18, 4)");
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.IsCurrent).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.ProductPriceHistoryCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PriceHistory_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.ProductPriceHistoryDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__ProductPr__Deact__740F363E");

               builder.HasOne(d => d.Unit)
                    .WithMany(p => p.ProductPriceHistories)
                    .HasForeignKey(d => d.UnitId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__ProductPr__UnitI__6A85CC04");

            builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.ProductPriceHistoryUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PriceHistory_UserModified");
           

        }
    }
}

