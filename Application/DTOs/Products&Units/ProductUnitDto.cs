

namespace Application.DTOs
{
    public record ProductUnitDto(
      int UnitId,
      int ProductId,
      string ProductName,
      string UnitName,
      string Barcode,
      decimal PiecesPerUnit,
      string? CurrencySymbol,
      decimal SalePrice
  );
}
