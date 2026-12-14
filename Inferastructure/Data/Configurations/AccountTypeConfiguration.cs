using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class AccountTypeConfiguration : IEntityTypeConfiguration<AccountType>
    {
        public void Configure(EntityTypeBuilder<AccountType> builder)
        {
            
                builder.HasKey(e => e.AccountTypeId).HasName("PK__AccountT__8F95854F06B02C97");

                builder.HasIndex(e => e.TypeName, "UQ_AccountTypeName").IsUnique();
                builder.ToTable("AccountTypes", tb => tb.HasTrigger("TRG_ProtectSystem_AccountTypes"));


                builder.Property(e => e.AccountTypeId).HasColumnName("AccountTypeID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.TypeName).HasMaxLength(50);

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.AccountTypeCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_AccountType_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.AccountTypeDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__AccountTy__Deact__7D439ABD");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.AccountTypeUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_AccountType_UserModified");
            
        }
    }
}