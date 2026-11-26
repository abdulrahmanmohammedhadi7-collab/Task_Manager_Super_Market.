namespace Application.DTOs.Customers
{
    public class CustomerDto
    {
        public int CustomerId { get; set; }
        public string Name { get; set; } = null!;
        public string Phone { get; set; } = null!;
        public decimal CreditLimit { get; set; }
        public decimal NetBalance { get; set; } // صافي الدين الحالي للعميل مباشرة في الجدول
        public bool IsActive { get; set; }
    }
}
