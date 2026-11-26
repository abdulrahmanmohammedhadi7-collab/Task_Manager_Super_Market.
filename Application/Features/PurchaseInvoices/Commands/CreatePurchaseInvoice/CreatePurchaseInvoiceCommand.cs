

using Application.Common.Models;
using MediatR;

namespace Application.Features.PurchaseInvoices.Commands.CreatePurchaseInvoice
{
    /// بيانات كل صنف داخل فاتورة المشتريات (مدخلات خام فقط - الإجماليات والتكاليف تُحسب في السيرفر)

    public sealed record CreatePurchaseInvoiceItemDto(
    int UnitId,                  // رقم وحدة الصنف المشتراة (كرتون / حبة) - لجلب ProductId ومعامل التحويل
    decimal Quantity,            // الكمية المشتراة المدفوع ثمنها (يجب أن تكون > 0)
    decimal BonusQuantity,       // الكمية المجانية/البونص من المورد (تُضاف للمخزون وتخفض التكلفة المحاسبية)
    decimal UnitPrice,           // سعر شراء الوحدة الواحدة بعملة الفاتورة الأصلية (سعودي أو يمني)
    decimal DiscountAmount,      // خصم المورد على هذا السطر بعملة الفاتورة الأصلية
    decimal TaxPercentage,       // نسبة الضريبة على هذا السطر (من 0 إلى 100)
    DateOnly? ExpiryDate = null  // تاريخ انتهاء الصلاحية (اختياري، ويسمح بتكرار الصنف لو اختلف التاريخ)
);

    /// بيانات كل دفعة فورية دُفعت للمورد لحظة تسجيل الفاتورة (تُترك القائمة فارغة لو الشراء آجل)
    public sealed record CreatePurchasePaymentItemDto(
        int MethodId,                // طريقة الدفع (1 كاش، 2 حوالة، 3 شبكة) - تُفحص من PaymentMethodCacheService
        int AccountId,               // الحساب المالي الذي خرج منه المال (1 الدرج، 3 الخزينة، 4 الكريمي، 5 العمقي)
        decimal Amount,              // المبلغ المدفوع بعملة الفاتورة الأصلية (لتخصيصه في PaymentAllocations)
        string? ReferenceNumber = null // رقم السند أو الحوالة (إلزامي إذا كانت طريقة الدفع تتطلب مرجعاً)
    );

    /// أمر إنشاء فاتورة مشتريات جديدة
    public sealed record CreatePurchaseInvoiceCommand(
        Guid IdempotencyKey,                                        // مفتاح فريد لمنع تكرار الفاتورة عند الضغطة المزدوجة
        int InvoiceTypeId,                                          // نوع فاتورة المشتريات (مرتبط بـ PurchaseInvoiceTypes)
        int SupplierId,                                             // رقم المورد (مرتبط بـ Suppliers لتحديث كشف حسابه)
        int LocationId,                                             // المخزن أو الفرع الذي استلم البضاعة فعلياً (Locations)
        int CurrencyId,                                             // عملة الفاتورة الموحّدة (1 يمني، 3 سعودي، 2 دولار)
        decimal? ExchangeRate,                                      // سعر الصرف (اختياري: لو null يقرأ الساري من ExchangeRateCacheService)
        int? PeriodId,                                              // رقم الوردية (اختياري: إلزامي فقط لو وُجد دفع من درج الكاشير 1)
        string? SupplierInvoiceNo,                                  // رقم فاتورة المورد الورقية (اختياري، ولا يتكرر لنفس المورد)
        string? Notes,                                              // ملاحظات إضافية على الفاتورة
        IReadOnlyList<CreatePurchaseInvoiceItemDto> Items,          // أصناف الفاتورة (سطر واحد على الأقل)
        IReadOnlyList<CreatePurchasePaymentItemDto>? Payments = null // الدفعات الفورية (اختياري: فارغة = فاتورة آجلة Credit)
    ) : IRequest<Result<string>>;
}
