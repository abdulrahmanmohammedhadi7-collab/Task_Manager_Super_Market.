namespace API._ٌRequests
{
    public class UpdateUnitRequest
    {
         public string UnitName { get; set; } = string.Empty;
         public string Barcode { get; set; } = string.Empty;
         public decimal PiecesPerUnit { get; set; }
         public int CurrencyId { get; set; }
         public decimal SalePrice { get; set; }

        
    }
}
