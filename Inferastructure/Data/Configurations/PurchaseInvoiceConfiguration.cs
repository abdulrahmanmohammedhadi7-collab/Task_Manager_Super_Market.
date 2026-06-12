using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class PurchaseInvoiceConfiguration : IEntityTypeConfiguration<PurchaseInvoice>
    {
        public void Configure(EntityTypeBuilder<PurchaseInvoice> builder)
        {

           
                builder.HasKey(e => e.InvoiceId).HasName("PK__Purchase__D796AAD5AF98EE1C");

                builder.HasIndex(e => e.InvoiceDate, "IX_PurchaseInvoices_Date").IsDescending();

                builder.HasIndex(e => new { e.SupplierId, e.SupplierInvoiceNo }, "UQ_PurchaseInvoice_SupplierNo")
                    .IsUnique()
                    .HasFilter("([SupplierInvoiceNo] IS NOT NULL)");

                builder.Property(e => e.InvoiceId).HasColumnName("InvoiceID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.CurrencyId).HasColumnName("CurrencyID");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.DiscountAmount).HasColumnType("decimal(18, 2)");
                builder.Property(e => e.ExchangeRate)
                    .HasDefaultValue(1m)
                    .HasColumnType("decimal(18, 4)");
                builder.Property(e => e.InvoiceDate)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.InvoiceTypeId).HasColumnName("InvoiceTypeID");
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.OriginalInvoiceId).HasColumnName("OriginalInvoiceID");
                builder.Property(e => e.PaymentStatusId).HasColumnName("PaymentStatusID");
                builder.Property(e => e.PeriodId).HasColumnName("PeriodID");
                builder.Property(e => e.RemainingAmountYer)
                    .HasComputedColumnSql("(CONVERT([decimal](18,2),case when ([TenderedCashYER]+[TenderedCashSAR]*[ExchangeRate])<[TotalAmount] then [TotalAmount]-([TenderedCashYER]+[TenderedCashSAR]*[ExchangeRate]) else (0) end))", true)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("RemainingAmountYER");
                builder.Property(e => e.ReturnedChangeYer)
                    .HasComputedColumnSql("(CONVERT([decimal](18,2),case when ([TenderedCashYER]+[TenderedCashSAR]*[ExchangeRate])>[TotalAmount] then ([TenderedCashYER]+[TenderedCashSAR]*[ExchangeRate])-[TotalAmount] else (0) end))", true)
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
                builder.Property(e => e.TotalPaidYer)
                    .HasComputedColumnSql("(CONVERT([decimal](18,2),[TenderedCashYER]+[TenderedCashSAR]*[ExchangeRate]))", true)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("TotalPaidYER");
                builder.Property(e => e.UserId).HasColumnName("UserID");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.PurchaseInvoiceCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PurchaseInvoices_CreatedBy");

                builder.HasOne(d => d.Currency).WithMany(p => p.PurchaseInvoices)
                    .HasForeignKey(d => d.CurrencyId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__PurchaseI__Curre__22CA2527");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.PurchaseInvoiceDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__PurchaseI__Deact__30242045");

                builder.HasOne(d => d.InvoiceType).WithMany(p => p.PurchaseInvoices)
                    .HasForeignKey(d => d.InvoiceTypeId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__PurchaseI__Invoi__1E05700A");

                builder.HasOne(d => d.OriginalInvoice).WithMany(p => p.InverseOriginalInvoice)
                    .HasForeignKey(d => d.OriginalInvoiceId)
                    .HasConstraintName("FK__PurchaseI__Origi__23BE4960");

                builder.HasOne(d => d.PaymentStatus).WithMany(p => p.PurchaseInvoices)
                    .HasForeignKey(d => d.PaymentStatusId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__PurchaseI__Payme__1EF99443");

                builder.HasOne(d => d.Period).WithMany(p => p.PurchaseInvoices)
                    .HasForeignKey(d => d.PeriodId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__PurchaseI__Perio__21D600EE");

                builder.HasOne(d => d.Supplier).WithMany(p => p.PurchaseInvoices)
                    .HasForeignKey(d => d.SupplierId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__PurchaseI__Suppl__1FEDB87C");

                builder.HasOne(d => d.User).WithMany(p => p.PurchaseInvoiceUsers)
                    .HasForeignKey(d => d.UserId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__PurchaseI__UserI__20E1DCB5");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.PurchaseInvoiceUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PurchaseInvoices_UserModified");
          

        }
    }
}


