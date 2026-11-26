namespace Application.DTOs;

public record ProductDetailsDto(
    int ProductId,
    string Name,
    int CategoryId,
    string CategoryName,
    int? SupplierId,
    string? SupplierName,
    int TaxClassId,
    string TaxClassName,
    decimal MinStockLevel,
    string? ImagePath,
    bool IsReturnable,
    bool IsQuickItem,
    bool IsActive,
    DateTime? CreatedAt,
    string? CreatedByUsername,
    DateTime? LastModified,
    string? ModifiedByUsername,
    DateTime? DeactivatedDate,
    string? DeactivatedByUsername,
    ProductUnitSummaryDto[] Units
);

public record ProductUnitSummaryDto(
    int UnitId,
    string UnitName,
    string Barcode,
    decimal PiecesPerUnit,
    string? CurrencySymbol,
    decimal SalePrice
);