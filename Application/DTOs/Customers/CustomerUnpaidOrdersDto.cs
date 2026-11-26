namespace Application.DTOs.Customers
{
    public record UnpaidOrderItemDto(
        int OrderId,
        string ReceiptNumber,
        DateTime OrderDate,
        int LocationId,          // 🌟 الجديد
        string LocationName,
        int PaymentStatusId,
        string PaymentStatusName,

        decimal OriginalTotalAmountYER,
        decimal GrossReturnedAmountYER,    // 👈 إجمالي البضاعة المرتجعة
        decimal NetOrderAmountYER,         // 👈 صافي الفاتورة بعد المرتجعات

        decimal PreviouslyPaidAmountYER,   // 👈 إجمالي السداد
        decimal CashRefundedAmountYER,     // 👈 المسترد نقداً للعميل
        decimal NetPaidAmountYER,          // 👈 صافي ما דפعه العميل فعلياً

        decimal RemainingDebtYER           // 👈 الدين المتبقي
    );

    // 2. 🌟 الكائن الشامل (Summary) الذي يجمع ديون العميل مع قائمة فواتيره 🌟
    public record CustomerUnpaidSummaryDto(
        int CustomerId,
        string CustomerName,

        // الرصيد الافتتاحي الكلي للعميل (يوم تم تسجيله في النظام)
        decimal OriginalOpeningBalanceYER,

        // المتبقي الفعلي من الرصيد الافتتاحي الذي لم يتم سداده حتى الآن
        decimal RemainingOpeningBalanceYER,

        // مجموع المبالغ المتبقية على جميع ఫواتير המبيعات (RemainingDebtYER)
        decimal TotalUnpaidInvoicesDebtYER,

        // 🌟 صافي الدين الكلي على العميل (الافتتاحي المتبقي + ديون הפواتير) 
        // يجب أن يتطابق 100% مع NetBalance في View_CustomerFullDetails
        decimal TotalNetDebtYER,

        // قائمة الفواتير المستحقة مرتبة من الأقدم للأحدث (FIFO)
        IReadOnlyList<UnpaidOrderItemDto> UnpaidInvoices
        );

}
