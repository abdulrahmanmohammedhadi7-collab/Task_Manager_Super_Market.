using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
    {
        public void Configure(EntityTypeBuilder<UserRole> builder)
        {
           
                builder.HasKey(e => new { e.UserId, e.RoleId }).HasName("PK__UserRole__AF27604F5EB3549D");

                builder.Property(e => e.UserId).HasColumnName("UserID");
                builder.Property(e => e.RoleId).HasColumnName("RoleID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.UserRoleCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_UserRoles_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.UserRoleDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__UserRoles__Deact__68D28DBC");

                builder.HasOne(d => d.Role).WithMany(p => p.UserRoles)
                    .HasForeignKey(d => d.RoleId)
                    .HasConstraintName("FK__UserRoles__RoleI__6319B466");

                builder.HasOne(d => d.User).WithMany(p => p.UserRoleUsers)
                    .HasForeignKey(d => d.UserId)
                    .HasConstraintName("FK__UserRoles__UserI__6225902D");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.UserRoleUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_UserRoles_UserModified");

        }
    }
}






