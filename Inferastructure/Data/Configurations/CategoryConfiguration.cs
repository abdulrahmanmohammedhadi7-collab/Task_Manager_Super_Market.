using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Inferastructure.Data.Configurations
{
    public class CategoryConfiguration : IEntityTypeConfiguration<Category>
    {
        public void Configure(EntityTypeBuilder<Category> builder)
        {
            builder.HasKey(e => e.CategoryId).HasName("PK__Categori__19093A2BDE37BE6E");

            builder.HasIndex(e => new { e.Name, e.ParentCategoryId }, "UQ_CategoryName_Child")
                .IsUnique()
                .HasFilter("([ParentCategoryID] IS NOT NULL)");

            builder.HasIndex(e => e.Name, "UQ_CategoryName_Root")
                .IsUnique()
                .HasFilter("([ParentCategoryID] IS NULL)");

            builder.Property(e => e.CategoryId).HasColumnName("CategoryID");
            builder.Property(e => e.CreatedAt)
                .HasPrecision(3)
                .HasDefaultValueSql("(sysdatetime())");
            builder.Property(e => e.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");
            builder.Property(e => e.DeactivatedDate).HasPrecision(3);
            builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
            builder.Property(e => e.LastModified)
                .HasPrecision(3)
                .HasDefaultValueSql("(sysdatetime())");
            builder.Property(e => e.Name).HasMaxLength(100);
            builder.Property(e => e.ParentCategoryId).HasColumnName("ParentCategoryID");

            builder.HasOne(d => d.CreatedByNavigation).WithMany(p => p.CategoryCreatedByNavigations)
                .HasForeignKey(d => d.CreatedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Category_CreatedBy");

            builder.HasOne(d => d.DeactivatedByUser).WithMany(p => p.CategoryDeactivatedByUsers)
                .HasForeignKey(d => d.DeactivatedByUserId)
                .HasConstraintName("FK__Categorie__Deact__2B0A656D");

            builder.HasOne(d => d.ParentCategory).WithMany(p => p.InverseParentCategory)
                .HasForeignKey(d => d.ParentCategoryId)
                .HasConstraintName("FK_Category_Parent");

            builder.HasOne(d => d.UserModifiedNavigation).WithMany(p => p.CategoryUserModifiedNavigations)
                .HasForeignKey(d => d.UserModified)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Category_UserModified");
        }
    }
}