using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class RegisterConfiguration : IEntityTypeConfiguration<Register>
    {
        public void Configure(EntityTypeBuilder<Register> builder)
        {

                builder.HasKey(e => e.RegisterId).HasName("PK_Registers_RegisterID");

                builder.HasIndex(e => new { e.LocationId, e.RegisterName }, "UQ_Registers_Location_RegisterName").IsUnique();

                builder.HasIndex(e => e.LocationId, "IX_Registers_LocationID");

                builder.Property(e => e.RegisterId).HasColumnName("RegisterID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.LocationId)
                    .HasColumnName("LocationID");
                builder.Property(e => e.RegisterName).HasMaxLength(50);

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.RegisterCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Register_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.RegisterDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Registers__Deact__4589517F");

                builder.HasOne(d => d.Location).WithMany(p => p.Registers)
                    .HasForeignKey(d => d.LocationId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Registers_Location");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.RegisterUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Register_UserModified");
            

        }
    }
}




