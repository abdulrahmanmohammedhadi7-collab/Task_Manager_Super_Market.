namespace API.Requests.Suppliers
{
    public record UpdateSupplierRequest(
      string Name,
      int DefaultCurrencyId,
      string? Phone,
      string? Notes
  );
}
