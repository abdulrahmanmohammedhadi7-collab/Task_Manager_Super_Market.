using Application.Interfaces.Models;

namespace Application.DTOs
{
    public class CustomerDto
    {
        public int CustomerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public decimal CurrentBalanceYER { get; set; }
        public decimal CurrentBalanceSAR { get; set; }
        public bool IsActive { get; set; }
    }
}
