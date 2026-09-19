namespace API._ٌRequests
{
    public class CreateCustomerRequest
    {
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public decimal CreditLimit { get; set; }     
        public int DefaultCurrencyId { get; set; }
    }
}
