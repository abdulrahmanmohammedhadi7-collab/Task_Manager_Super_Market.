using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class OrderDetailConfiguration : IEntityTypeConfiguration<OrderDetail>
    {
        public void Configure(EntityTypeBuilder<OrderDetail> builder)
        {


                builder.HasKey(e => e.OrderDetailId).HasName("PK__OrderDet__D3B9D30CE8CE9204");

                builder.HasIndex(e => e.OrderId, "IX_OrderDetails_OrderID");

                builder.HasIndex(e => e.OriginalOrderDetailId, "IX_OrderDetails_OriginalOrderDetailID").HasFilter("([OriginalOrderDetailID] IS NOT NULL)");

                builder.HasIndex(e => e.UnitId, "IX_OrderDetails_UnitID");

                builder.Property(e => e.OrderDetailId).HasColumnName("OrderDetailID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.CurrencyId).HasColumnName("CurrencyID");
                builder.Property(e => e.DamagedQuantity).HasColumnType("decimal(18, 3)");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.DiscountAmount).HasColumnType("decimal(18, 4)");
                builder.Property(e => e.ExchangeRate)
                    .HasDefaultValue(1m)
                    .HasColumnType("decimal(18, 4)");
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.OrderId).HasColumnName("OrderID");
                builder.Property(e => e.OriginalOrderDetailId).HasColumnName("OriginalOrderDetailID");
                builder.Property(e => e.PromoId).HasColumnName("PromoID");
                builder.Property(e => e.Quantity).HasColumnType("decimal(18, 3)");
                builder.Property(e => e.SubTotalBaseYer)
                    .HasComputedColumnSql("(CONVERT([decimal](18,2),([Quantity]*[UnitPrice]-[DiscountAmount])*[ExchangeRate]+((([Quantity]*[UnitPrice]-[DiscountAmount])*[ExchangeRate])*[TaxPercentage])/(100)))", true)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("SubTotalBaseYER");
                builder.Property(e => e.TaxAmountYer)
                    .HasComputedColumnSql("(CONVERT([decimal](18,2),((([Quantity]*[UnitPrice]-[DiscountAmount])*[ExchangeRate])*[TaxPercentage])/(100)))", true)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("TaxAmountYER");
                builder.Property(e => e.TaxPercentage).HasColumnType("decimal(5, 2)");
                builder.Property(e => e.UnitId).HasColumnName("UnitID");
                builder.Property(e => e.UnitPrice).HasColumnType("decimal(18, 4)");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.OrderDetailCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_OrderDetails_CreatedBy");

                builder.HasOne(d => d.Currency).WithMany(p => p.OrderDetails)
                    .HasForeignKey(d => d.CurrencyId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__OrderDeta__Curre__47FBA9D6");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.OrderDetailDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__OrderDeta__Deact__52793849");

                builder.HasOne(d => d.Order).WithMany(p => p.OrderDetails)
                    .HasForeignKey(d => d.OrderId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__OrderDeta__Order__442B18F2");

                builder.HasOne(d => d.OriginalOrderDetail).WithMany(p => p.InverseOriginalOrderDetail)
                    .HasForeignKey(d => d.OriginalOrderDetailId)
                    .HasConstraintName("FK__OrderDeta__Origi__451F3D2B");

                builder.HasOne(d => d.Promo).WithMany(p => p.OrderDetails)
                    .HasForeignKey(d => d.PromoId)
                    .HasConstraintName("FK__OrderDeta__Promo__4AD81681");

                builder.HasOne(d => d.Unit).WithMany(p => p.OrderDetails)
                    .HasForeignKey(d => d.UnitId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__OrderDeta__UnitI__46136164");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.OrderDetailUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_OrderDetails_UserModified");
         

        }
    }
}