using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class UserConfiguration : IEntityTypeConfiguration<User>
    {
        public void Configure(EntityTypeBuilder<User> builder)
        {
           
                builder.HasKey(e => e.UserId).HasName("PK__Users__1788CCAC77A8D471");

                builder.ToTable("Users", tb =>
                {
                  tb.HasTrigger("TRG_ProtectSystemUser");
                  tb.HasTrigger("TRG_ProtectSystemUser_SoftDelete");
                });

               builder.HasIndex(e => e.Username, "UQ__Users__536C85E425AC9B38").IsUnique();

                builder.Property(e => e.UserId).HasColumnName("UserID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.FailedLoginAttempts).HasDefaultValue(0);
            builder.Property(e => e.IsActive)
                          .IsRequired()
                         .HasDefaultValue(true);
            builder.Property(e => e.LastLoginDate).HasPrecision(3);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.PasswordHash).HasMaxLength(256);
                builder.Property(e => e.Username).HasMaxLength(50);

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.InverseCreatedByNavigation)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Users_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.InverseDeactivatedByUser)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Users__Deactivat__3C69FB99");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.InverseUserModifiedNavigation)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Users_UserModified");
           



        }
    }
}






