using Domain.Entities_Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configurations
{
    public class ViewSupplierFullDetailsConfiguration
        : IEntityTypeConfiguration<ViewSupplierFullDetails>
    {
        public void Configure(EntityTypeBuilder<ViewSupplierFullDetails> builder)
        {
            builder.HasNoKey();

            builder.ToView("View_SupplierFullDetails");

            // بيانات المورد
            builder.Property(x => x.SupplierID)
                .HasColumnName("SupplierID");

            builder.Property(x => x.Name)
                .HasColumnName("Name");

            builder.Property(x => x.Phone)
                .HasColumnName("Phone");

            builder.Property(x => x.Notes)
                .HasColumnName("Notes");

            builder.Property(x => x.IsActive)
                .HasColumnName("IsActive");

            // العملة الافتراضية للمورد
            builder.Property(x => x.DefaultCurrencyID)
                .HasColumnName("DefaultCurrencyID");

            builder.Property(x => x.DefaultCurrencyName)
                .HasColumnName("DefaultCurrencyName");

            // بيانات العملة الخاصة بالرصيد
            builder.Property(x => x.CurrencyID)
                .HasColumnName("CurrencyID");

            builder.Property(x => x.CurrencyCode)
                .HasColumnName("CurrencyCode");

            builder.Property(x => x.Symbol)
                .HasColumnName("Symbol");

            // الأرصدة
            builder.Property(x => x.OpeningBalance)
                .HasColumnName("OpeningBalance")
                .HasPrecision(18, 4);

            builder.Property(x => x.TotalPurchases)
                .HasColumnName("TotalPurchases")
                .HasPrecision(18, 4);

            builder.Property(x => x.TotalPayments)
                .HasColumnName("TotalPayments")
                .HasPrecision(18, 4);

            builder.Property(x => x.NetBalance)
                .HasColumnName("NetBalance")
                .HasPrecision(18, 4);

            // بيانات التتبع
            builder.Property(x => x.CreatedAt)
                .HasColumnName("CreatedAt");

            builder.Property(x => x.CreatedBy)
                .HasColumnName("CreatedBy");

            builder.Property(x => x.LastModified)
                .HasColumnName("LastModified");

            builder.Property(x => x.UserModified)
                .HasColumnName("UserModified");

            builder.Property(x => x.DeactivatedByUserID)
                .HasColumnName("DeactivatedByUserID");

            builder.Property(x => x.DeactivatedDate)
                .HasColumnName("DeactivatedDate");
        }
    }
}