namespace Application.DTOs.Suppliers
{
    public record SupplierCurrencyBalanceBriefDto(
      int CurrencyId,
      string CurrencyCode,
      string? Symbol,
      decimal NetBalance
  );

    public class SupplierListItemDto
    {
        public int SupplierId { get; set; }
        public string Name { get; set; } = null!;
        public string? Phone { get; set; }
        public int DefaultCurrencyId { get; set; }
        public string? DefaultCurrencyName { get; set; }
        public bool IsActive { get; set; }
        public IReadOnlyList<SupplierCurrencyBalanceBriefDto> Balances { get; set; } = Array.Empty<SupplierCurrencyBalanceBriefDto>();
    }

}
