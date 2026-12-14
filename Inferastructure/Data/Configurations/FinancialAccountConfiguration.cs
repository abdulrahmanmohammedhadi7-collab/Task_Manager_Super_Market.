

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class FinancialAccountConfiguration : IEntityTypeConfiguration<FinancialAccount>
    {
        public void Configure(EntityTypeBuilder<FinancialAccount> builder)
        {
                builder.HasKey(e => e.AccountId).HasName("PK__Financia__349DA5860503797A");

                builder.HasIndex(e => e.AccountName, "UQ__Financia__406E0D2E006CAB6F").IsUnique();
                builder.ToTable("FinancialAccounts", tb =>tb.HasTrigger("TRG_ProtectSystemFinancialAccounts"));


                builder.Property(e => e.AccountId).HasColumnName("AccountID");
                builder.Property(e => e.AccountName).HasMaxLength(100);
                builder.Property(e => e.AccountTypeId).HasColumnName("AccountTypeID");
                builder.Property(e => e.BaseCurrencyId).HasColumnName("BaseCurrencyID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");

                builder.HasOne(d => d.AccountType).WithMany(p => p.FinancialAccounts)
                    .HasForeignKey(d => d.AccountTypeId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Financial__Accou__0662F0A3");

                builder.HasOne(d => d.BaseCurrency).WithMany(p => p.FinancialAccounts)
                    .HasForeignKey(d => d.BaseCurrencyId)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK__Financial__BaseC__075714DC");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.FinancialAccountCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_FinancialAccounts_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.FinancialAccountDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Financial__Deact__0E04126B");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.FinancialAccountUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_FinancialAccounts_UserModified");
          

        }
    }
}