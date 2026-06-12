using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class PurchaseInvoiceDetailConfiguration : IEntityTypeConfiguration<PurchaseInvoiceDetail>
    {
        public void Configure(EntityTypeBuilder<PurchaseInvoiceDetail> builder)
        {
            builder.HasKey(e => e.DetailId).HasName("PK__Purchase__135C314D8E567183");

                builder.HasIndex(e => e.InvoiceId, "IX_PurchaseInvoiceDetails_InvoiceID");

                builder.HasIndex(e => e.UnitId, "IX_PurchaseInvoiceDetails_UnitID");

                builder.Property(e => e.DetailId).HasColumnName("DetailID");
                builder.Property(e => e.BonusQuantity).HasColumnType("decimal(18, 3)");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.CurrencyId).HasColumnName("CurrencyID");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.DiscountAmount).HasColumnType("decimal(18, 4)");
                builder.Property(e => e.ExchangeRate)
                    .HasDefaultValue(1m)
                    .HasColumnType("decimal(18, 4)");
                builder.Property(e => e.InvoiceId).HasColumnName("InvoiceID");
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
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

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.PurchaseInvoiceDetailCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PurchaseInvoiceDetails_CreatedBy");

                builder.HasOne(d => d.Currency).WithMany(p => p.PurchaseInvoiceDetails)
                    .HasForeignKey(d => d.CurrencyId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__PurchaseI__Curre__5DEAEAF5");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.PurchaseInvoiceDetailDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__PurchaseI__Deact__668030F6");

                builder.HasOne(d => d.Invoice).WithMany(p => p.PurchaseInvoiceDetails)
                    .HasForeignKey(d => d.InvoiceId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__PurchaseI__Invoi__5B0E7E4A");

                builder.HasOne(d => d.Unit).WithMany(p => p.PurchaseInvoiceDetails)
                    .HasForeignKey(d => d.UnitId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__PurchaseI__UnitI__5C02A283");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.PurchaseInvoiceDetailUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PurchaseInvoiceDetails_UserModified");
         
        }
    }
}



