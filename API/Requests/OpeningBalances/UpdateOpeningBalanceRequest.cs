namespace API.Requests.OpeningBalances
{
    public record UpdateOpeningBalanceRequest(
       decimal Amount,
       int? CustomerId,
       int? SupplierId
   );
}
