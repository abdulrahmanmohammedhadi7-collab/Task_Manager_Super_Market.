using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class SettingConfiguration : IEntityTypeConfiguration<Setting>
    {
        public void Configure(EntityTypeBuilder<Setting> builder)
        {

            
                builder.HasKey(e => e.SettingId).HasName("PK__Settings__54372AFD17455049");

                builder.HasIndex(e => e.SettingKey, "UQ__Settings__01E719ADC1F72541").IsUnique();

                builder.ToTable("Settings", tb =>tb.HasTrigger("TRG_ProtectSystemSettings"));

                builder.Property(e => e.SettingId).HasColumnName("SettingID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.Description).HasMaxLength(250);
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");

                builder.Property(s => s.DataType)
                  .HasMaxLength(20)
                  .IsRequired();
           
                builder.Property(s => s.SettingGroup)
                  .HasMaxLength(50)
                  .IsRequired()
                  .HasDefaultValue("GENERAL");


                builder.Property(s => s.IsSystem)
                  .IsRequired()
                  .HasDefaultValue(false);

                builder.Property(e => e.SettingKey).HasMaxLength(50);

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.SettingCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Settings_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.SettingDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Settings__Deacti__5629CD9C");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.SettingUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Settings_UserModified");
            

        }
    }
}





