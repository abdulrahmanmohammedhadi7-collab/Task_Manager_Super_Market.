namespace API.Requests
{
    public class CreateOpeningBalanceRequest
    {
       public int? CustomerId { get; set; }
       public int? SupplierId { get; set; }
       public int CurrencyId { get; set; }
       public decimal Amount { get; set; }

    }
}
