

namespace Application.DTOs
{
    public class ProductUnitSummaryDto
    {
        public int UnitId { get; set; }
        public string UnitName { get; set; } = string.Empty;
        public string Barcode { get; set; } = string.Empty;
        public decimal PiecesPerUnit { get; set; }
        public string? CurrencySymbol { get; set; } 
        public decimal SalePrice { get; set; }
    }
}
