namespace API.Requests.PaymentBatches
{
    public sealed record CancelPaymentBatchRequest(string? Reason = null);

}
