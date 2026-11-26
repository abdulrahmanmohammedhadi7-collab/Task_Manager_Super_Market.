using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class PurchaseReturnConfiguration : IEntityTypeConfiguration<PurchaseReturn>
    {
        public void Configure(EntityTypeBuilder<PurchaseReturn> builder)
        {

                builder.HasKey(e => e.PurchaseReturnId).HasName("PK__Purchase__2C33C688D067F577");

                builder.HasIndex(e => e.PeriodId, "IX_PurchaseReturns_PeriodID");


               builder.HasIndex(e => e.ReturnNumber, "UQ_PurchaseReturns_ReturnNumber").IsUnique();
               builder.HasIndex(e => e.IdempotencyKey, "IX_PurchaseReturns_IdempotencyKey").IsUnique();
               builder.HasIndex(e => e.PurchaseInvoiceId, "IX_PurchaseReturns_PurchaseInvoiceID");
               builder.HasIndex(e => new { e.SupplierId, e.ReturnDate }, "IX_PurchaseReturns_Supplier_Date")
                  .IsDescending(false, true);
               builder.HasIndex(e => e.LocationId, "IX_PurchaseReturns_LocationID");


                builder.Property(e => e.PurchaseReturnId).HasColumnName("PurchaseReturnID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.ReturnNumber).HasMaxLength(50).IsRequired();
                builder.Property(e => e.IdempotencyKey).IsRequired();
                builder.Property(e => e.CurrencyId).HasColumnName("CurrencyID");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.ExchangeRate)
                    .HasDefaultValue(1m)
                    .HasColumnType("decimal(18, 4)");
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.PeriodId).HasColumnName("PeriodID");
                builder.Property(e => e.PurchaseInvoiceId).HasColumnName("PurchaseInvoiceID");
                builder.Property(e => e.ReturnDate)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.SupplierId).HasColumnName("SupplierID");
                builder.Property(e => e.TaxAmount).HasColumnType("decimal(18, 2)");
                builder.Property(e => e.TotalCreditAmount).HasColumnType("decimal(18, 2)");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.PurchaseReturnCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PurchaseReturns_CreatedBy");

                builder.HasOne(d => d.Currency).WithMany(p => p.PurchaseReturns)
                    .HasForeignKey(d => d.CurrencyId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__PurchaseR__Curre__0ABD916C");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.PurchaseReturnDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__PurchaseR__Deact__125EB334");

                builder.HasOne(d => d.Period).WithMany(p => p.PurchaseReturns)
                    .HasForeignKey(d => d.PeriodId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__PurchaseR__Perio__08D548FA");

                builder.HasOne(d => d.PurchaseInvoice).WithMany(p => p.PurchaseReturns)
                    .HasForeignKey(d => d.PurchaseInvoiceId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__PurchaseR__Purch__05F8DC4F");

                builder.HasOne(d => d.Supplier).WithMany(p => p.PurchaseReturns)
                    .HasForeignKey(d => d.SupplierId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__PurchaseR__Suppl__06ED0088");

                builder.HasOne(d => d.Location)
                         .WithMany()
                         .HasForeignKey(d => d.LocationId)
                         .OnDelete(DeleteBehavior.ClientSetNull)
                         .HasConstraintName("FK_PurchaseReturns_Location");

            builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.PurchaseReturnUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PurchaseReturns_UserModified");

        }
    }
}




