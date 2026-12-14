

using Domain.Entities_Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Inferastructure.Data.Configurations
{
    public class ViewSupplierOutstandingInvoiceConfiguration : IEntityTypeConfiguration<ViewSupplierOutstandingInvoice>
    {
          public void Configure(EntityTypeBuilder<ViewSupplierOutstandingInvoice> builder)
          {
             // تعريف الكيان على أنه SQL View وليس جدولاً عادياً
              builder.HasNoKey();

              builder.ToView("View_SupplierOutstandingInvoices");


          }
        
    }
}

