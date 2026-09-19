

namespace Application.DTOs
{
    public class SupplierListItemDto
    {
        public int SupplierId { get; set; }

        public int DefaultCurrencyId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public bool IsActive { get; set; }
    }

}
