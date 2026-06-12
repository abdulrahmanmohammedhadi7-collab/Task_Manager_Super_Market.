using Domain.Entities;
using Domain.Entities_Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class ViewSupplierOpeningBalanceConfiguration : IEntityTypeConfiguration<ViewSupplierOpeningBalance>
    {
        public void Configure(EntityTypeBuilder<ViewSupplierOpeningBalance> builder)
        {
         
                builder
                    .HasNoKey()
                    .ToView("View_SupplierOpeningBalances");

                builder.Property(e => e.Name).HasMaxLength(150);
                builder.Property(e => e.OpeningBalanceSar)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("OpeningBalanceSAR");
                builder.Property(e => e.OpeningBalanceYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("OpeningBalanceYER");
                builder.Property(e => e.SupplierId).HasColumnName("SupplierID");
                builder.Property(e => e.TotalOpeningYer)
                    .HasColumnType("decimal(38, 6)")
                    .HasColumnName("TotalOpeningYER");

        }
    }
}







