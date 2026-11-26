using System;
using System.Collections.Generic;

namespace Application.DTOs.Orders;

// 1. تفاصيل كل صنف داخل الفاتورة (مجهز لشاشة العرض وشاشة المرتجعات معاً!)
public record OrderDetailItemDto(
    int OrderDetailId,
    int UnitId,
    string UnitName,
    string Barcode,
    int ProductId,
    string ProductName,
    bool IsReturnable,                  // هل يقبل المرتجع؟
    decimal PiecesPerUnitSnapshot,      // معامل التحويل التاريخي وقت البيع

    // الكميات (الأصلية، والمرتجعة سابقاً، والمتبقية القابلة للإرجاع اليوم)
    decimal OriginalQuantity,
    decimal PreviouslyReturnedQuantity,
    decimal PreviouslyDamagedQuantity,
    decimal RemainingReturnableQuantity, // 🌟 جاهزة للفرونت إند لوضعها كحد أقصى في شاشة المرتجع!

    // الأسعار والضرائب والخصومات
    decimal UnitPrice,
    int CurrencyId,
    string CurrencyCode,
    decimal ExchangeRate,
    decimal DiscountAmountYER,
    bool IsFreeItem,
    int? PromoId,
    string TaxTypeSnapshot,
    decimal TaxValueSnapshot,
    decimal TaxAmountYER,
    decimal SubTotalBaseYER,

    // 🌟 سعر استرداد الوحدة الواحدة الصافي باليمني (لعرضه فوراً للكاشير عند اختيار الصنف للإرجاع)
    decimal UnitRefundPriceYER
);

// 2. ملخص الدفعات التي سددت هذه الفاتورة
public record OrderPaymentAllocationDto(
    int AllocationId,
    int TransactionId,
    string MethodName,
    string AccountName,
    string CurrencyCode,
    decimal OriginalPaidAmount,
    decimal ExchangeRateUsed,
    decimal AllocatedAmountYER,
    DateTime AllocationDate,
    string? ReferenceNumber
);

// 3. الكائن الرئيسي الشامل للفاتورة
public record OrderFullDetailsDto(
    int OrderId,
    string ReceiptNumber,
    DateTime OrderDate,

    // بيانات الوردية والكاشير والفرع
    int PeriodId,
    string PeriodName,
    int LocationId,
    string LocationName,
    int CashierUserId,
    string CashierUsername,

    // بيانات العميل (إن وجد)
    int? CustomerId,
    string? CustomerName,
    string? CustomerPhone,

    // حالات الفاتورة
    int OrderTypeId,
    string OrderTypeName,
    int OrderStatusId,
    string OrderStatusName,
    int PaymentStatusId,
    string PaymentStatusName,

    // 🌟 الملخص المالي الدقيق للفاتورة 🌟
    decimal TotalAmountYER,             // إجمالي الفاتورة الأصلي
    decimal TotalDiscountAmountYER,     // إجمالي الخصم
    decimal TotalTaxAmountYER,          // إجمالي الضريبة
    decimal TotalReturnedAmountYER,     // إجمالي المرتجعات السابقة على هذه الفاتورة
    decimal NetOrderAmountYER,          // صافي الفاتورة بعد طرح المرتجعات
    decimal NetPaidAmountYER,           // صافي ما دُفع للفاتورة (بعد طرح أي استرداد نقدي سابق)
    decimal RemainingDebtYER,           // المتبقي كدين على الفاتورة حتى هذه اللحظة!

    string? Notes,
    bool IsActive,

    // القوائم التفصيلية
    IReadOnlyList<OrderDetailItemDto> Items,
    IReadOnlyList<OrderPaymentAllocationDto> Payments
);