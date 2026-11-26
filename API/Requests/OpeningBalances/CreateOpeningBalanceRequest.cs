namespace API.Requests.OpeningBalances
{
    public record CreateOpeningBalanceRequest(
     int? CustomerId,
     int? SupplierId,
     int CurrencyId,
     decimal Amount
 );
}
