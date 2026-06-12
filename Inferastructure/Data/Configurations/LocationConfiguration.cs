
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class LocationConfiguration : IEntityTypeConfiguration<Location>
    {
        public void Configure(EntityTypeBuilder<Location> builder)
        {
            
                builder.HasKey(e => e.LocationId).HasName("PK__Location__E7FEA47707673392");

                builder.HasIndex(e => e.LocationName, "UQ__Location__F946BB84EF4DE54E").IsUnique();

                builder.Property(e => e.LocationId).HasColumnName("LocationID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.LocationName).HasMaxLength(100);

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.LocationCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Locations_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.LocationDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Locations__Deact__4BAC3F29");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.LocationUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Locations_UserModified");
            

        }
    }
}