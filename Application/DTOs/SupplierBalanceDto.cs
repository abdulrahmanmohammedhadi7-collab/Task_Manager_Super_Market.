

namespace Application.DTOs
{
    public class SupplierBalanceDto
    {
        public int SupplierId { get; init; }
        public string Name { get; init; } = string.Empty;
        public decimal CurrentBalanceYER { get; init; }
        public decimal CurrentBalanceSAR { get; init; }
        public decimal? TotalBalanceYER { get; init; }
    }
}
