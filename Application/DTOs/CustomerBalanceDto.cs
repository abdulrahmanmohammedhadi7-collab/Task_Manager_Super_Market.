

namespace Application.DTOs
{
    public class CustomerBalanceDto
    {
        public int CustomerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal CurrentBalanceYER { get; set; }
        public decimal CurrentBalanceSAR { get; set; }
        public decimal? TotalBalanceYER { get; set; }
    }
}
