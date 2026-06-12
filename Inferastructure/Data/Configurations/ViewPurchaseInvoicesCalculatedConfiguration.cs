using Domain.Entities;
using Domain.Entities_Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class ViewPurchaseInvoicesCalculatedConfiguration : IEntityTypeConfiguration<ViewPurchaseInvoicesCalculated>
    {
        public void Configure(EntityTypeBuilder<ViewPurchaseInvoicesCalculated> builder)
        {

            
                builder
                    .HasNoKey()
                    .ToView("View_PurchaseInvoices_Calculated");

                builder.Property(e => e.CalculatedTotalPaidYer)
                    .HasColumnType("decimal(38, 6)")
                    .HasColumnName("CalculatedTotalPaidYER");
                builder.Property(e => e.CreatedAt).HasPrecision(3);
                builder.Property(e => e.CurrencyId).HasColumnName("CurrencyID");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.DiscountAmount).HasColumnType("decimal(18, 2)");
                builder.Property(e => e.ExchangeRate).HasColumnType("decimal(18, 4)");
                builder.Property(e => e.InvoiceDate).HasPrecision(3);
                builder.Property(e => e.InvoiceId).HasColumnName("InvoiceID");
                builder.Property(e => e.InvoiceTypeId).HasColumnName("InvoiceTypeID");
                builder.Property(e => e.LastModified).HasPrecision(3);
                builder.Property(e => e.OriginalInvoiceId).HasColumnName("OriginalInvoiceID");
                builder.Property(e => e.PaymentStatusId).HasColumnName("PaymentStatusID");
                builder.Property(e => e.PeriodId).HasColumnName("PeriodID");
                builder.Property(e => e.RemainingAmountYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("RemainingAmountYER");
                builder.Property(e => e.ReturnedChangeYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("ReturnedChangeYER");
                builder.Property(e => e.SupplierId).HasColumnName("SupplierID");
                builder.Property(e => e.SupplierInvoiceNo).HasMaxLength(50);
                builder.Property(e => e.TaxAmount).HasColumnType("decimal(18, 2)");
                builder.Property(e => e.TenderedCashSar)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("TenderedCashSAR");
                builder.Property(e => e.TenderedCashYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("TenderedCashYER");
                builder.Property(e => e.TotalAmount).HasColumnType("decimal(18, 2)");
                builder.Property(e => e.TotalAmountBaseYer)
                    .HasColumnType("decimal(37, 6)")
                    .HasColumnName("TotalAmountBaseYER");
                builder.Property(e => e.TotalPaidYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("TotalPaidYER");
                builder.Property(e => e.UserId).HasColumnName("UserID");
           
        }
    }
}






