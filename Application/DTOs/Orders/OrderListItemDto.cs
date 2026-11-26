using System;

namespace Application.DTOs.Orders;

public record OrderListItemDto(
    int OrderId,
    string ReceiptNumber,           // رقم الفاتورة المطبوع (INV-0000001)
    DateTime OrderDate,             // تاريخ ووقت الفاتورة
    int PeriodId,
    string PeriodName,              // اسم الوردية
    string LocationName,            // اسم المعرض/الفرع
    string CashierUsername,         // اسم الكاشير البائع
    int? CustomerId,
    string CustomerName,            // اسم العميل (أو "عميل نقدي عابر" إذا كان null)
    int OrderStatusId,
    string OrderStatusName,         // حالة الطلب (مكتمل)
    int PaymentStatusId,
    string PaymentStatusName,       // حالة الدفع (Paid مدفوع / Credit آجل / Partial جزئي)
    decimal TotalAmountYER,         // إجمالي الفاتورة
    decimal DiscountAmountYER,      // إجمالي الخصم
    decimal TaxAmountYER,           // إجمالي الضريبة
    int ItemsCount,                 // عدد الأصناف في السلة (لعرضه كرقم سريع في الجدول)
    bool HasReturns,                // 🌟 هل تم عمل مرتجع على هذه الفاتورة؟ (لوضع أيقونة تنبيه في الشاشة)
    bool IsActive
);