namespace API.Requests.Customer
{
    public record CreateCustomerRequest(
        string Name,
        string Phone,
        decimal CreditLimit,
        int DefaultCurrencyId
    );
}
