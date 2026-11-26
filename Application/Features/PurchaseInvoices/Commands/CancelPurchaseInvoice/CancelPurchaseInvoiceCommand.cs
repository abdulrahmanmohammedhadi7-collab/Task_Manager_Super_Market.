using Application.Common.Models;
using MediatR;

namespace Application.Features.PurchaseInvoices.Commands.CancelPurchaseInvoice
{
    /// <summary>
    /// أمر إلغاء/تعطيل فاتورة مشتريات خاطئة وعكس أثرها المخزني والمالي
    /// </summary>
    public sealed record CancelPurchaseInvoiceCommand(
        int InvoiceId,          // رقم فاتورة المشتريات المراد إلغاؤها (يُؤخذ من المسار {id:int} في الكونترولر)
        string? Reason = null   // سبب الإلغاء (اختياري، يُلحق بعمود Notes لتوثيق سبب الإلغاء للمراجعة المحاسبية)
    ) : IRequest<Result<bool>>;
}
