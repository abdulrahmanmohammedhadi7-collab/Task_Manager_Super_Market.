namespace API._ٌRequests
{
    public class UpdateCustomerRequest
    {
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public decimal CreditLimitYER { get; set; }
        public decimal CreditLimitSAR { get; set; }
    }
}
