

namespace Application.DTOs.Products_Units
{
    public record QuickItemDto(
        int ProductId,
        string Name,
        string? ImagePath,
        int BaseUnitId,
        string BaseUnitName,
        string BaseBarcode,
        decimal SalePrice,
        int CurrencyId,
        string? CurrencySymbol
    );
}
