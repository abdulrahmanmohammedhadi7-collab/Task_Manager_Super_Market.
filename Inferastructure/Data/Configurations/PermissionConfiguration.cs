using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class PermissionConfiguration : IEntityTypeConfiguration<Permission>
    {
        public void Configure(EntityTypeBuilder<Permission> builder)
        {
                builder.HasKey(e => e.PermissionId).HasName("PK__Permissi__EFA6FB0F023C5951");

                builder.HasIndex(e => e.PermissionCode, "UQ__Permissi__91FE5750631CB88C").IsUnique();

                builder.Property(e => e.PermissionId).HasColumnName("PermissionID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.Description).HasMaxLength(150);
                builder.Property(e => e.GroupId).HasColumnName("GroupID");
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.PermissionCode).HasMaxLength(50);

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.PermissionCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Permission_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.PermissionDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Permissio__Deact__50FB042B");

                builder.HasOne(d => d.Group).WithMany(p => p.Permissions)
                    .HasForeignKey(d => d.GroupId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Permissions_Groups");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.PermissionUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Permission_UserModified");
         

        }
    }
}

