namespace API._ٌRequests
{
    public class SearchProductsRequest
    {
        public string? SearchTerm { get; set; }
        public int? SupplierId { get; set; }
        public bool? IsActive { get; set; }
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
