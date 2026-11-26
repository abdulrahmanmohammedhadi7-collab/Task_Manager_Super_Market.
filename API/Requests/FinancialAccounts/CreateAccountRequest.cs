namespace API.Requests.FinancialAccounts
{
    public class CreateAccountRequest
    {
        public string AccountName { get; set; } = string.Empty;
        public int AccountTypeId { get; set; }
        public int BaseCurrencyId { get; set; }
    }
}
