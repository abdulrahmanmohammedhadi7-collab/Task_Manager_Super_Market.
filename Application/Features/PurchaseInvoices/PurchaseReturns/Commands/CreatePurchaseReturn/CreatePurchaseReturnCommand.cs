
using Application.Common.Models;
using MediatR;

namespace Application.Features.PurchaseInvoices.PurchaseReturns.Commands.CreatePurchaseReturn
{
    /// <summary>
    /// بيانات كل صنف مرتجع للمورد داخل إيصال المرتجع
    /// </summary>
    public sealed record CreatePurchaseReturnItemDto(
        int DetailId,               // رقم السطر الأصلي في فاتورة المشتريات (PurchaseInvoiceDetails) للتحقق من الكمية وسعر الاسترداد
        int ReasonTypeId,           // سبب الإرجاع من InventoryReasons (يُفحص أن IsPurchaseReturnAllowed == true)
        decimal QuantityReturned    // الكمية المرتجعة من نفس وحدة الشراء الأصلية (يجب أن تكون > 0)
    );

    /// <summary>
    /// أمر إنشاء مرتجع مشتريات للمورد
    /// </summary>
    public sealed record CreatePurchaseReturnCommand(
        Guid IdempotencyKey,                             // مفتاح فريد لمنع تكرار المرتجع وخصم المخزون مرتين عند الضغطة المزدوجة
        int PurchaseInvoiceId,                           // رقم فاتورة المشتريات الأصلية (يُؤخذ منها المورد والعملة والصرف تلقائياً)
        int? LocationId,                                 // المخزن الذي تُسحب منه البضاعة (اختياري: لو null يُسحب من نفس مخزن الفاتورة الأصلية)
        int? PeriodId,                                   // رقم الوردية (اختياري: إلزامي فقط لو دخل المبلغ المسترد من المورد في درج الكاشير 1)
        int? CashRefundAccountId,                        // الحساب المالي المستلم للمبلغ (مطلوب فقط إذا زادت قيمة المرتجع عن دين الفاتورة المتبقي)
        int? CashRefundMethodId,                         // طريقة استلام المبلغ المسترد (مطلوبة فقط عند وجود مبلغ مسترد من المورد)
        string? CashRefundReferenceNumber,               // رقم المرجع/الحوالة (إلزامي فقط إذا كانت طريقة الاستلام تتطلب مرجعاً)
        string? Notes,                                   // ملاحظات إضافية (مثل اسم مندوب المورد المستلم للمرتجع)
        IReadOnlyList<CreatePurchaseReturnItemDto> Items // قائمة الأصناف المرتجعة (سطر واحد على الأقل بدون تكرار DetailId)
    ) : IRequest<Result<string>>;
}
