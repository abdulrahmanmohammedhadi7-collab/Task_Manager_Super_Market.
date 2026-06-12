using Domain.Entities;
using Domain.Entities_Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class ViewCustomerBalanceConfiguration : IEntityTypeConfiguration<ViewCustomerBalance>
    {
        public void Configure(EntityTypeBuilder<ViewCustomerBalance> builder)
        {
          
                builder
                    .HasNoKey()
                    .ToView("View_CustomerBalances");

                builder.Property(e => e.CurrentBalanceSar)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("CurrentBalanceSAR");
                builder.Property(e => e.CurrentBalanceYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("CurrentBalanceYER");
                builder.Property(e => e.CustomerId).HasColumnName("CustomerID");
                builder.Property(e => e.Name).HasMaxLength(150);
                builder.Property(e => e.TotalBalanceYer)
                    .HasColumnType("decimal(38, 6)")
                    .HasColumnName("TotalBalanceYER");
            
        }
    }
}






