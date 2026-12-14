using System;
using System.Collections.Generic;

namespace API.Requests.Order;

// 🌟 رأس הפاتورة
public record CreateOrderRequest(
    Guid IdempotencyKey,
    int? CustomerId,
    int PeriodId,
    string? Notes,
     // 🌟 السحر החדيد: مصفوفة الدفعات (כاش + شبكة + ...)
     CreateOrderPaymentRequest[]? Payments,
     CreateOrderDetailRequest[] Details // 🌟 قائمة تفاصيل الفاتورة
   
);

// 🌟 סطور הפاتورة (الابن)
public record CreateOrderDetailRequest(
    int UnitId,
    decimal Quantity

);


// 🌟 سطر الدفع (الابن الأول)
public record CreateOrderPaymentRequest(
    int MethodId,             // 💵 طريقة الدفع (1=كاش، 2=تحويل، 3=شبكة).
    int AccountId,            // 🏦 الحساب/الخزينة التي ستدخل فيها الفلوس (مثلاً: درج الكاشير 1، أو بنك التضامن).
    int CurrencyId,           // 💱 عملة هذا المبلغ (1=يمني، 2=سعودي).
    decimal Amount,           // 💸 المبلغ الذي أعطاه الزبون للكاشير من هذه العملة.
    string? ReferenceNumber,  // 🔢 رقم المرجع (إجباري في الباك إند إذا كانت الطريقة "شبكة" أو "تحويل").
    string? Notes
);