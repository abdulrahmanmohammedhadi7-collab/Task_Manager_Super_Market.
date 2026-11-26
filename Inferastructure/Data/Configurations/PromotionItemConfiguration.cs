using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations
{
    public class PromotionItemConfiguration : IEntityTypeConfiguration<PromotionItem>
    {
        public void Configure(EntityTypeBuilder<PromotionItem> builder)
        {
            builder.ToTable("PromotionItems");
            builder.HasKey(e => e.PromoItemID);


            builder.HasIndex(e => new { e.PromoID, e.CategoryID })
                   .IsUnique()
                   .HasDatabaseName("UQ_PromoItems_Category")
                   .HasFilter("[CategoryID] IS NOT NULL AND [IsActive] = 1");

            builder.HasIndex(e => new { e.PromoID, e.ProductID })
                   .IsUnique()
                   .HasDatabaseName("UQ_PromoItems_Product")
                   .HasFilter("[ProductID] IS NOT NULL AND [IsActive] = 1");


            // الفهارس الثلاثة الجديدة
            builder.HasIndex(e => e.PromoID, "IX_PromotionItems_Active_Cache")
                  .IncludeProperties(e => new { e.ProductID, e.CategoryID })
                  .HasFilter("([IsActive]=(1))");

            builder.HasIndex(e => e.ProductID, "IX_PromotionItems_ProductID")
                  .HasFilter("([ProductID] IS NOT NULL AND [IsActive]=(1))");

            builder.HasIndex(e => e.CategoryID, "IX_PromotionItems_CategoryID")
                  .HasFilter("([CategoryID] IS NOT NULL AND [IsActive]=(1))");


            builder.Property(e => e.PromoID).HasColumnName("PromoID");
            builder.Property(e => e.ProductID).HasColumnName("ProductID");
            builder.Property(e => e.CategoryID).HasColumnName("CategoryID");

            builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
            builder.Property(e => e.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSDATETIME()");
            builder.Property(e => e.LastModified).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSDATETIME()");
            builder.Property(e => e.DeactivatedDate).HasColumnType("datetime2(3)");


            // العلاقات
            builder.HasOne(e => e.Promotion).WithMany(p => p.PromotionItems).HasForeignKey(e => e.PromoID).OnDelete(DeleteBehavior.ClientSetNull);
            builder.HasOne(e => e.Category).WithMany().HasForeignKey(e => e.CategoryID).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(e => e.Product).WithMany().HasForeignKey(e => e.ProductID).OnDelete(DeleteBehavior.Restrict);

            // עلاقات التتبع
            builder.HasOne(e => e.CreatedByUser).WithMany().HasForeignKey(e => e.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(e => e.UserModifiedByUser).WithMany().HasForeignKey(e => e.UserModified).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(e => e.DeactivatedByUser).WithMany().HasForeignKey(e => e.DeactivatedByUserID).OnDelete(DeleteBehavior.Restrict);

          
        }
    }
}