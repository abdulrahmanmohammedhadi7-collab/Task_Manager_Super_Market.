using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class PermissionGroupConfiguration : IEntityTypeConfiguration<PermissionGroup>
    {
        public void Configure(EntityTypeBuilder<PermissionGroup> builder)
        {
                builder.HasKey(e => e.GroupId).HasName("PK__Permissi__149AF30AA2A19113");

                builder.HasIndex(e => e.GroupName, "UQ_GroupName").IsUnique();

                builder.Property(e => e.GroupId).HasColumnName("GroupID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.GroupName).HasMaxLength(50);
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.PermissionGroupCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PermissionGroup_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.PermissionGroupDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Permissio__Deact__6AEFE058");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.PermissionGroupUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_PermissionGroup_UserModified");
           
        }
    }
}

