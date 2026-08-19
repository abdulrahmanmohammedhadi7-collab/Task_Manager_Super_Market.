namespace API.Requests
{
    public class UpdateAccountRequest
    {
        public string AccountName { get; set; } = string.Empty;
        public int AccountTypeId { get; set; }
        public int BaseCurrencyId { get; set; }
    }
}
