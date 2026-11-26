

using Domain.Entities_Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Inferastructure.Data.Configurations
{
    public class View_CustomerOutstandingInvoicesConfiguration : IEntityTypeConfiguration<View_CustomerOutstandingInvoices>
    {
        public void Configure(EntityTypeBuilder<View_CustomerOutstandingInvoices> builder)
        {
            builder.HasNoKey();
            builder.ToView("View_CustomerOutstandingInvoices");

            // إخبار EF Core بأسماء الأعمدة إذا كانت مختلفة، وضبط الـ decimal
            builder.Property(e => e.OriginalTotalAmountYER).HasColumnType("decimal(18,2)");
            builder.Property(e => e.GrossReturnedAmountYER).HasColumnType("decimal(18,2)");
            builder.Property(e => e.CashRefundedAmountYER).HasColumnType("decimal(18,2)");
            builder.Property(e => e.PreviouslyPaidAmountYER).HasColumnType("decimal(18,2)");
            builder.Property(e => e.NetOrderAmountYER).HasColumnType("decimal(18,2)");

            // 🌟 العمود الجديد
            builder.Property(e => e.NetPaidAmountYER).HasColumnType("decimal(18,2)");

            builder.Property(e => e.RemainingDebtYER).HasColumnType("decimal(18,2)");
        }
    }
}
