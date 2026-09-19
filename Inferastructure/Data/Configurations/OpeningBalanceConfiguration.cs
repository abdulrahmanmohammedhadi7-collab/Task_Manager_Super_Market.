using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configurations;

public class OpeningBalanceConfiguration : IEntityTypeConfiguration<OpeningBalance>
{
    public void Configure(EntityTypeBuilder<OpeningBalance> builder)
    {
        builder.HasKey(e => e.BalanceId);

        // 🌟 ضبط اسم الجدول במطابقة לـ SQL
        builder.ToTable("OpeningBalances");

        // ضبط نوع الـ Amount للمال (لعدم ضياع الهللات)
        builder.Property(e => e.Amount)
            .HasColumnType("decimal(18,2)")
            .IsRequired();

        // 🌟 1. الفهارس المفلترة (لعدم التكرار للمفعلين فقط)
        builder.HasIndex(e => new { e.SupplierId, e.CurrencyId }, "UQ_Active_Opening_Supplier")
            .IsUnique()
            .HasFilter("[IsActive] = 1 AND [SupplierID] IS NOT NULL");

        builder.HasIndex(e => new { e.CustomerId, e.CurrencyId }, "UQ_Active_Opening_Customer")
            .IsUnique()
            .HasFilter("[IsActive] = 1 AND [CustomerID] IS NOT NULL");

        // 🌟 2. قيود قاعدة البيانات (Check Constraints)
        builder.ToTable(t => t.HasCheckConstraint("CK_Opening_Target", "([SupplierID] IS NOT NULL AND [CustomerID] IS NULL) OR ([CustomerID] IS NOT NULL AND [SupplierID] IS NULL)"));
        builder.ToTable(t => t.HasCheckConstraint("CK_OpeningBalance_CustomerCurrency", "([CustomerID] IS NULL OR [CurrencyID] = 1)")); 
        builder.ToTable(t => t.HasCheckConstraint("CK_Opening_Deactivation", "([IsActive]=1 OR ([IsActive]=0 AND [DeactivatedByUserID] IS NOT NULL AND [DeactivatedDate] IS NOT NULL))"));

        // 🌟 3. العلاقات (Foreign Keys)
        builder.HasOne(d => d.Currency)
            .WithMany()
            .HasForeignKey(d => d.CurrencyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(d => d.Supplier)
            .WithMany()
            .HasForeignKey(d => d.SupplierId)
            .OnDelete(DeleteBehavior.Cascade); // או Restrict حسب الـ SQL שלך

        builder.HasOne(d => d.Customer)
            .WithMany()
            .HasForeignKey(d => d.CustomerId)
            .OnDelete(DeleteBehavior.Cascade); // أو Restrict

        // علاقات الـ Audit
        builder.HasOne(d => d.CreatedByNavigation)
            .WithMany()
            .HasForeignKey(d => d.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(d => d.UserModifiedNavigation)
            .WithMany()
            .HasForeignKey(d => d.UserModified)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(d => d.DeactivatedByUser)
            .WithMany()
            .HasForeignKey(d => d.DeactivatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}