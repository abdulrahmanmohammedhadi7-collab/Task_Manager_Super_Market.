using Domain.Entities_Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configurations
{
    public class ViewCustomerFullDetailsConfiguration
        : IEntityTypeConfiguration<ViewCustomerFullDetails>
    {
        public void Configure(EntityTypeBuilder<ViewCustomerFullDetails> builder)
        {
            builder.HasNoKey();

            builder.ToView("View_CustomerFullDetails");

            builder.Property(x => x.CustomerId)
                .HasColumnName("CustomerID");

            builder.Property(x => x.Name)
                .HasColumnName("Name");

            builder.Property(x => x.Phone)
                .HasColumnName("Phone");

            builder.Property(x => x.IsActive)
                .HasColumnName("IsActive");

            builder.Property(x => x.CreatedAt)
                .HasColumnName("CreatedAt");

            builder.Property(x => x.CreatedBy)
                .HasColumnName("CreatedBy");

            builder.Property(x => x.LastModified)
                .HasColumnName("LastModified");

            builder.Property(x => x.UserModified)
                .HasColumnName("UserModified");

            builder.Property(x => x.DeactivatedByUserId)
                .HasColumnName("DeactivatedByUserID");

            builder.Property(x => x.DeactivatedDate)
                .HasColumnName("DeactivatedDate");

            builder.Property(x => x.OpeningBalance)
                .HasColumnName("OpeningBalance")
                .HasPrecision(18, 4);

            builder.Property(x => x.TotalCreditSales)
                .HasColumnName("TotalCreditSales")
                .HasPrecision(18, 4);

            builder.Property(x => x.TotalPayments)
                .HasColumnName("TotalPayments")
                .HasPrecision(18, 4);

            builder.Property(x => x.NetBalance)
                .HasColumnName("NetBalance")
                .HasPrecision(18, 4);
        }
    }
}