

namespace Application.DTOs
{
    public class ProductUnitDto
    {
        public int UnitId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;   
        public string Barcode { get; set; } = string.Empty;
        public decimal PiecesPerUnit { get; set; }
        public string? CurrencySymbol { get; set; }
        public decimal SalePrice { get; set; }
    }
}
