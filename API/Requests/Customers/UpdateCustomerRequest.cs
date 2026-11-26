namespace API.Requests.Customer
{
    public record UpdateCustomerRequest(
       string Name,
       string Phone,
       decimal CreditLimit,
       int DefaultCurrencyId
   );
}
