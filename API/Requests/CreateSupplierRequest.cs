namespace API._ٌRequests
{
    public class CreateSupplierRequest
    {
       public string Name { get; set; } = string.Empty;
       public int  DefaultCurrencyId { get; set; }
       public string? Phone {  get; set; }
       public string? Notes { get; set; }

    }
}
