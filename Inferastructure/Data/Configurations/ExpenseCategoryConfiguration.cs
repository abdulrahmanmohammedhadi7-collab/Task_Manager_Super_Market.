
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;

namespace Inferastructure.Data.Configurations
{
    public class ExpenseCategoryConfiguration : IEntityTypeConfiguration<ExpenseCategory>
    {
        public void Configure(EntityTypeBuilder<ExpenseCategory> builder)
        {
            {
                builder.HasKey(e => e.ExpenseCategoryId).HasName("PK__ExpenseC__9C2C63D85F4AE319");

                builder.HasIndex(e => new { e.Name, e.ParentCategoryId }, "UQ_ExpenseCategoryName_Child")
                    .IsUnique()
                    .HasFilter("([ParentCategoryID] IS NOT NULL)");

                builder.HasIndex(e => e.Name, "UQ_ExpenseCategoryName_Root")
                    .IsUnique()
                    .HasFilter("([ParentCategoryID] IS NULL)");

                builder.Property(e => e.ExpenseCategoryId).HasColumnName("ExpenseCategoryID");
                builder.Property(e => e.CreatedAt)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
                builder.Property(e => e.DeactivatedDate).HasPrecision(3);
                builder.Property(e => e.IsActive).HasDefaultValue(true);
                builder.Property(e => e.IsTaxDeductible).HasDefaultValue(true);
                builder.Property(e => e.LastModified)
                    .HasPrecision(3)
                    .HasDefaultValueSql("(sysdatetime())");
                builder.Property(e => e.Name).HasMaxLength(100);
                builder.Property(e => e.ParentCategoryId).HasColumnName("ParentCategoryID");

                builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.ExpenseCategoryCreatedByNavigations)
                    .HasForeignKey(d => d.CreatedBy)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_ExpenseCategory_CreatedBy");

                builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.ExpenseCategoryDeactivatedByUsers)
                    .HasForeignKey(d => d.DeactivatedByUserId)
                    .HasConstraintName("FK__ExpenseCa__Deact__1F98B2C1");

                builder.HasOne(d => d.ParentCategory).WithMany(p => p.InverseParentCategory)
                    .HasForeignKey(d => d.ParentCategoryId)
                    .HasConstraintName("FK_ExpenseCategory_Parent");

                builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.ExpenseCategoryUserModifiedNavigations)
                    .HasForeignKey(d => d.UserModified)
                    .OnDelete(DeleteBehavior.ClientSetNull)
                    .HasConstraintName("FK_ExpenseCategory_UserModified");

            }
        }
    }
}