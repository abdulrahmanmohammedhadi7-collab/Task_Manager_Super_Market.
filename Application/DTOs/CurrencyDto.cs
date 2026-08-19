

namespace Application.DTOs
{
    public class CurrencyDto
    {
        public int CurrencyId { get; set; }
        public string CurrencyCode { get; set; } = string.Empty;
        public string CurrencyName { get; set; } = string.Empty;
        public string? Symbol { get; set; } 
        public bool IsBase { get; set; }
        public bool IsActive { get; set; }
    }
}
