namespace API._ٌRequests
{
    public class CreateProductRequest
    {
        public string Name { get; set; } = null!;
        public int CategoryId { get; set; }
        public int? SupplierId { get; set; }
        public int TaxClassId { get; set; }
        public decimal MinStockLevel { get; set; }
        public string? ImagePath { get; set; }
        public bool IsReturnable { get; set; }
        public bool IsQuickItem { get; set; }
    }
}
