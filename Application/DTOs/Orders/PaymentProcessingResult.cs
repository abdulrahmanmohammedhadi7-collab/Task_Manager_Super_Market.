namespace Application.DTOs.Orders
{
    public record PaymentProcessingResult(
        int PaymentStatusId,       // (1 = Paid, 2 = Unpaid/Credit, 3 = Partial)
        decimal TotalPaidYER,      // إجمالي ما دفعه الزبون فعلياً (بعد تحويله لليمني)
        decimal ReturnedChangeYER, // الباقي الذي أرجعه الكاشير للزبون
        decimal RemainingDebtYER   // المتبقي כدين على الزبون
    );
}
