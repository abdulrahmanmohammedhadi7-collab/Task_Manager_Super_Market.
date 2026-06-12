using Domain.Entities;
using Domain.Entities_Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class ViewCustomerCreditStatusConfiguration : IEntityTypeConfiguration<ViewCustomerCreditStatus>
    {
        public void Configure(EntityTypeBuilder<ViewCustomerCreditStatus> builder)
        {


                builder
                    .HasNoKey()
                    .ToView("View_CustomerCreditStatus");

                builder.Property(e => e.CreditLimitSar)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("CreditLimitSAR");
                builder.Property(e => e.CreditLimitYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("CreditLimitYER");
                builder.Property(e => e.CustomerId).HasColumnName("CustomerID");
                builder.Property(e => e.Name).HasMaxLength(150);
                builder.Property(e => e.TotalLimitYer)
                    .HasColumnType("decimal(38, 6)")
                    .HasColumnName("TotalLimitYER");

        }
    }
}






