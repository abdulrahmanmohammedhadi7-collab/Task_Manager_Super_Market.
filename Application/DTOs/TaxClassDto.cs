

namespace Application.DTOs
{
    public class TaxClassDto
    {
        public int TaxClassId { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public string CalculationType { get; set; } = string.Empty; // 🌟 جديد (PERCENTAGE, FIXED, EXEMPT)
        public decimal DefaultRate { get; set; } 
        public string? Description { get; set; } 
        public bool IsActive { get; set; }


    }
}
