using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
    {
        public void Configure(EntityTypeBuilder<Customer> builder)
        {
            
                builder.HasKey(e => e.CustomerId).HasName("PK__Customer__A4AE64B81250CC58");

                builder.HasIndex(e => e.Phone, "IX_Customers_Active").HasFilter("([IsActive]=(1))");

                builder.HasIndex(e => e.Name, "UQ_Customer_Name").IsUnique();

                builder.HasIndex(e => e.Phone, "UQ__Customer__5C7E359E621572A8").IsUnique();

                builder.Property(e => e.CustomerId).HasColumnName("CustomerID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.CreditLimitSar)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("CreditLimitSAR");
                builder.Property(e => e.CreditLimitYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("CreditLimitYER");
                builder.Property(e => e.CurrentBalanceSar)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("CurrentBalanceSAR");
                builder.Property(e => e.CurrentBalanceYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("CurrentBalanceYER");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.Name).HasMaxLength(150);
                builder.Property(e => e.OpeningBalanceSar)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("OpeningBalanceSAR");
                builder.Property(e => e.OpeningBalanceYer)
                    .HasColumnType("decimal(18, 2)")
                    .HasColumnName("OpeningBalanceYER");
                builder.Property(e => e.Phone).HasMaxLength(9);

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.CustomerCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Customers_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.CustomerDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__Customers__Deact__3E1D39E1");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.CustomerUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_Customers_UserModified");
          
        }
    }
}