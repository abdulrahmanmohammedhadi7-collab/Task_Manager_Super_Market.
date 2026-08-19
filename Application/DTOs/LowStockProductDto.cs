
namespace Application.DTOs
{
    public class LowStockProductDto
    {
        public int ProductId { get; set; }
        public string? Name { get; set; }
        public decimal MinStockLevel { get; set; }
        public decimal CurrentTotalQuantity { get; set; }
    }
}
