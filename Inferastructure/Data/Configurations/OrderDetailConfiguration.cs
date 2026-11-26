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

                builder.ToTable("OrderDetails");

                builder.HasKey(e => e.OrderDetailId).HasName("PK__OrderDet__D3B9D30CE8CE9204");

                builder.HasIndex(e => e.OrderId, "IX_OrderDetails_OrderID");

                builder.HasIndex(e => e.OriginalOrderDetailId, "IX_OrderDetails_OriginalOrderDetailID").HasFilter("([OriginalOrderDetailID] IS NOT NULL)");

                builder.HasIndex(e => e.UnitId, "IX_OrderDetails_UnitID");

                builder.Property(e => e.OrderDetailId).HasColumnName("OrderDetailID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(od => od.IsReturnableSnapshot).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.CurrencyId).HasColumnName("CurrencyID");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.DiscountAmount).HasColumnType("decimal(18, 4)");
                builder.Property(e => e.ExchangeRate)
                    .HasDefaultValue(1m)
                    .HasColumnType("decimal(18, 4)");
                builder.Property(e => e.PiecesPerUnitSnapshot).HasColumnType("decimal(18, 3)").HasDefaultValue(1).IsRequired();
                builder.Property(e => e.IsActive).HasDefaultValue(true).IsRequired(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.OrderId).HasColumnName("OrderID");
                builder.Property(e => e.OriginalOrderDetailId).HasColumnName("OriginalOrderDetailID");
                builder.Property(e => e.PromoId).HasColumnName("PromoID");
                builder.Property(e => e.Quantity).HasColumnType("decimal(18, 3)");
                builder.Property(e => e.UnitCostSnapshot).HasColumnType("decimal(18,4)").HasDefaultValue(0);
                builder.Property(e => e.TaxAmountYer).HasColumnType("decimal(18,2)").HasDefaultValue(0);
                builder.Property(e => e.SubTotalBaseYer).HasColumnType("decimal(18,2)").HasDefaultValue(0);
                builder.Property(e => e.ProfitAmountYER).HasColumnType("decimal(18,2)").HasDefaultValue(0);

                builder.Property(e => e.TaxTypeSnapshot).IsRequired().HasMaxLength(20);

                builder.Property(e => e.TaxValueSnapshot).HasColumnType("decimal(18,4)");

            // 🌟 إخبار EF Core أن هذه الأعمدة محسوبة في SQL Server 
            // لكي لا يرسل قيمة להا ويقرأها आلياً بعد הـ SaveChanges
            builder.Property(e => e.TaxAmountYer)
                .HasColumnType("decimal(18,2)")
                .ValueGeneratedOnAddOrUpdate(); // 🌟 السحر כאن

            builder.Property(e => e.SubTotalBaseYer)
                .HasColumnType("decimal(18,2)")
                .ValueGeneratedOnAddOrUpdate(); // 🌟

            // 🌟 ضبط العلاقة החדيدة مع فئة الضريبة
            builder.HasOne(d => d.TaxClass)
                .WithMany() // افتراضياً אין List בـ TaxClass
                .HasForeignKey(d => d.TaxClassId)
                .OnDelete(DeleteBehavior.Restrict); builder.Property(e => e.UnitId).HasColumnName("UnitID");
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

                builder.HasOne(e => e.OriginalOrderDetail)
                .WithMany(o => o.InverseOriginalOrderDetail)
                .HasForeignKey(e => e.OriginalOrderDetailId)
                .OnDelete(DeleteBehavior.Restrict);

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