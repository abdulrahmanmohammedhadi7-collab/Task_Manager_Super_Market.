using Domain.Entities;
using Domain.Entities_Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class ViewSupplierBalanceConfiguration : IEntityTypeConfiguration<ViewSupplierBalance>
    {
        public void Configure(EntityTypeBuilder<ViewSupplierBalance> builder)
        {
           
                builder
                    .HasNoKey()
                    .ToView("View_SupplierBalances");

                builder.Property(e => e.CurrentBalanceSar)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("CurrentBalanceSAR");
                builder.Property(e => e.CurrentBalanceYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("CurrentBalanceYER");
                builder.Property(e => e.Name).HasMaxLength(150);
                builder.Property(e => e.SupplierId).HasColumnName("SupplierID");
                builder.Property(e => e.TotalBalanceYer)
                    .HasColumnType("decimal(38, 6)")
                    .HasColumnName("TotalBalanceYER");
        
        }
    }
}






