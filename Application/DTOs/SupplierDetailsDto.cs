

namespace Application.DTOs
{
    public class SupplierDetailsDto
    {
        public int SupplierId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string? Notes { get; set; }
        public bool IsActive { get; set; }
        public string DefaultCurrencyName { get; set; } = string.Empty;
        public int DefaultCurrencyId { get; set; }
        public SupplierBalanceDto[] Balances { get; set; } = []; 
        public int CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }

        public DateTime? LastModified { get; set; }
        public int UserModified { get; set; }

        public int? DeactivatedByUserId { get; set; }
        public DateTime? DeactivatedDate { get; set; }
    }
}
