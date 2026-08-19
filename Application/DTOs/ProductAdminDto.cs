

namespace Application.DTOs
{
    public class ProductAdminDto
    {

        public int ProductId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string? SupplierName { get; set; } 
        public bool IsActive { get; set; }
    }
}

