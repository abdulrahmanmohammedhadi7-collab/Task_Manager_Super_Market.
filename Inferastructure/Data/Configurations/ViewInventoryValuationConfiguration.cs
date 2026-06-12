using Domain.Entities;
using Domain.Entities_Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class ViewInventoryValuationConfiguration : IEntityTypeConfiguration<ViewInventoryValuation>
    {
        public void Configure(EntityTypeBuilder<ViewInventoryValuation> builder)
        {
                builder
                    .HasNoKey()
                    .ToView("View_InventoryValuation");

                builder.Property(e => e.BaseSalePrice).HasColumnType("decimal(18, 4)");
                builder.Property(e => e.CurrencyId).HasColumnName("CurrencyID");
                builder.Property(e => e.ProductId).HasColumnName("ProductID");
                builder.Property(e => e.ProductName).HasMaxLength(200);
                builder.Property(e => e.TotalBaseQuantity).HasColumnType("decimal(38, 3)");
                builder.Property(e => e.TotalValue).HasColumnType("decimal(18, 2)");
                builder.Property(e => e.UnitName).HasMaxLength(50);

        }
    }
}






