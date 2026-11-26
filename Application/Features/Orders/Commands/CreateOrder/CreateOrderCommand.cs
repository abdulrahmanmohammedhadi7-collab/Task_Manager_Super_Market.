using Application.Common.Models;
using MediatR;

namespace Application.Features.Orders.Commands.CreateOrder;


// ==========================================
// 1. الأمر الرئيسي لإنشاء الفاتورة (The Main Command)
// ==========================================
public sealed record CreateOrderCommand(
 Guid IdempotencyKey,      // 🛡️ مفتاح الحماية لمنع حفظ نفس الفاتورة مرتين (بسبب ضعف الإنترنت).
    int PeriodId,             // ⏰ رقم وردية الكاشير المفتوحة حالياً (لربط المبيعات بالدرج الصحيح).
    int? CustomerId,          // 👤 رقم العميل (NULL = زبون عابر/نقدي لا يحتاج تسجيل اسمه).
    string? Notes,            // 📝 أي ملاحظات يريد الكاشير طباعتها أو حفظها في الفاتورة.
  


    // 📦 سلة المشتريات (الأصناف)
    IReadOnlyList<CreateOrderDetailCommand> Details,
    // 💰 مصفوفة المدفوعات لدعم (الدفع المختلط: كاش وشبكة ويمني وسعودي في نفس الفاتورة)
    // إذا كانت القائمة فارغة/NULL، يعني الفاتورة (دين 100%) مسجلة على العميل.
    IReadOnlyList<CreateOrderPaymentCommand>? Payments
) : IRequest<Result<string>>;



// ==========================================
// 2. تفاصيل الأصناف في السلة (Order Details)
// ==========================================
public sealed record CreateOrderDetailCommand(
    int UnitId,               // 🏷️ رقم وحدة المنتج (لكي نفرق بين بيع "حبة" وبيع "كرتون").
    decimal Quantity         // ⚖️ الكمية المباعة (تقبل كسور لمنتجات الوزن مثل الخضار 1.5).

    // ⚠️ ملاحظة هندسية: لا نطلب UnitPrice من الواجهة لحماية النظام من التلاعب، السيرفر سيجلب السعر الحقيقي!
);

// ==========================================
// 3. تفاصيل الدفعيات (Order Payments)
// ==========================================
public sealed record CreateOrderPaymentCommand(
    int MethodId,             // 💵 طريقة الدفع (1=كاش، 2=تحويل، 3=شبكة).
    int AccountId,            // 🏦 الحساب/الخزينة التي ستدخل فيها الفلوس (مثلاً: درج الكاشير 1، أو بنك التضامن).
    int CurrencyId,           // 💱 عملة هذا المبلغ (1=يمني، 2=سعودي).
    decimal Amount,           // 💸 المبلغ الذي أعطاه الزبون للكاشير من هذه العملة.
    string? ReferenceNumber,  // 🔢 رقم المرجع (إجباري في الباك إند إذا كانت الطريقة "شبكة" أو "تحويل").
    string? Notes
);


