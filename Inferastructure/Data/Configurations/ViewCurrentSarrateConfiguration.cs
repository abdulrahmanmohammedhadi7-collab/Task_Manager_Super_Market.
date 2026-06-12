using Domain.Entities;
using Domain.Entities_Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class ViewCurrentSarrateConfiguration : IEntityTypeConfiguration<ViewCurrentSarrate>
    {
        public void Configure(EntityTypeBuilder<ViewCurrentSarrate> builder)
        {

            
                builder
                    .HasNoKey()
                    .ToView("View_CurrentSARRate");

                builder.Property(e => e.RateToLocal).HasColumnType("decimal(18, 4)");
          
        }
    }
}






