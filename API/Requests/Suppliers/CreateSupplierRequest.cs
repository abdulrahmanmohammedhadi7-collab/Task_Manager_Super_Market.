namespace API.Requests.Suppliers
{
    public record CreateSupplierRequest(
     string Name,
     int DefaultCurrencyId,
     string? Phone,
     string? Notes
 );
}
