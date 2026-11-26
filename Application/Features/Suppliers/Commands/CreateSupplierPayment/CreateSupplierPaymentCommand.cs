

using Application.Common.Models;
using Application.DTOs.Suppliers;
using MediatR;

namespace Application.Features.Suppliers.Commands.CreateSupplierPayment
{
    public sealed record SupplierPaymentLineDto(
        int MethodId,                   // طريقة الدفع (1 كاش، 2 حوالة، 3 شبكة)
        int AccountId,                  // الحساب المالي (1 الدرج، 3 الخزينة، 4 الكريمي، 5 العمقي)
        decimal Amount,                 // المبلغ المدفوع بعملة السداد (CurrencyId)
        string? ReferenceNumber = null  // رقم المرجع/الحوالة (إلزامي لو الطريقة تتطلب مرجعاً)
    );
    public sealed record CreateSupplierPaymentCommand(
        Guid IdempotencyKey,                                  // مفتاح منع التكرار
        int? PeriodId,                                        // اختياري: إلزامي فقط لو وُجد سحب من درج الكاشير الرئيسي (1)
        int SupplierId,                                       // رقم المورد (من المسار)
        int CurrencyId,                                       // عملة السداد والمستحقات (1 يمني، 3 سعودي، 2 دولار)
        decimal? ExchangeRate,                                // اختياري: لو null يُقرأ السعر الحالي من ExchangeRateCacheService
        string? Notes,                                        // ملاحظات سند الصرف
        IReadOnlyList<SupplierPaymentLineDto> Payments,       // تفاصيل المبالغ والحسابات المدفوع منها
        IReadOnlyList<int>? SpecificInvoiceIdsToPay = null    // اختياري: لتسديد فواتير محددة بدلاً من FIFO العام
    ) : IRequest<Result<SupplierPaymentResultDto>>;

}
