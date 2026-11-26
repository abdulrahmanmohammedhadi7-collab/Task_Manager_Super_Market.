namespace API.Requests.Periods_Registers
{
    public sealed record OpenPeriodRequest(int RegisterId, string Name, decimal OpeningCashYER);
}
