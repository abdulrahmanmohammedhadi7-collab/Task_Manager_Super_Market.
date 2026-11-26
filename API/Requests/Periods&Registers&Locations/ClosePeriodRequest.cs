namespace API.Requests.Periods_Registers
{
    public sealed record ClosePeriodRequest(decimal ActualCashYER, string? ClosingNotes = null);
}
