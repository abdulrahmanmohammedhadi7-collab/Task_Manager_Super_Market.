namespace API.Requests
{
    public class CreateTaxClassRequest
    {
        public string ClassName { get; set; } = string.Empty;
        public string CalculationType { get; set; }  = string.Empty; // 🌟 جديد (PERCENTAGE, FIXED, EXEMPT)
        public decimal DefaultRate { get; set; } = 0; // 🌟
        public string? Description { get; set; } // 🌟
    }
}
