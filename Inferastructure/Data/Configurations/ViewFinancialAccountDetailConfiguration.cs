using Domain.Entities_Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Inferastructure.Data.Configurations
{
    public class ViewFinancialAccountDetailConfiguration : IEntityTypeConfiguration<ViewFinancialAccountDetail>
    {
        public void Configure(EntityTypeBuilder<ViewFinancialAccountDetail> builder)
        {
            builder.HasNoKey();
            builder.ToView("View_FinancialAccountDetails");

            builder.Property(v => v.AccountId).HasColumnName("AccountID");
            builder.Property(v => v.AccountName).HasMaxLength(100);
            builder.Property(v => v.AccountTypeId).HasColumnName("AccountTypeID");
            builder.Property(v => v.AccountTypeName).HasMaxLength(50);
            builder.Property(v => v.BaseCurrencyId).HasColumnName("BaseCurrencyID");
            builder.Property(v => v.CurrencyCode).HasMaxLength(3);
            builder.Property(v => v.DeactivatedByUserId).HasColumnName("DeactivatedByUserID");

            builder.Property(v => v.TotalIn).HasColumnType("decimal(18, 2)");
            builder.Property(v => v.TotalOut).HasColumnType("decimal(18, 2)");
            builder.Property(v => v.NetBalance).HasColumnType("decimal(18, 2)");
        }
    }
}
