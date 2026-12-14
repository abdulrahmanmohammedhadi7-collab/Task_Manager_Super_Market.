using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class RoleConfiguration : IEntityTypeConfiguration<Role>
    {
        public void Configure(EntityTypeBuilder<Role> builder)
        {
            
                builder.HasKey(e => e.RoleId).HasName("PK__Roles__8AFACE3AB7CFBB85");

                builder.HasIndex(e => e.RoleName, "UQ_Roles_RoleName").IsUnique();
                builder.ToTable("Roles", tb =>tb.HasTrigger("TRG_ProtectSystemRoles"));


                builder.Property(e => e.RoleId).HasColumnName("RoleID");
                builder.Property(e => e.IsSystem).HasDefaultValue(false);
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.RoleName).HasMaxLength(50);

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.RoleCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Role_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.RoleDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Roles__Deactivat__5E8A0973");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.RoleUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Role_UserModified");
          

        }
    }
}




