using Application.Interfaces.Models;

namespace Application.DTOs.Reports.OperationalReports;

public sealed record LowStockAlertItemDto(
    int ProductId,
    string ProductName,
    int CategoryId,
    string CategoryName,
    string? BaseUnitName,
    string? Barcode,
    decimal CurrentStockBaseQty,
    decimal MinStockLevel,
    decimal ShortageQty,
    bool IsOutOfStock,
    decimal CurrentBaseUnitCostYER,
    int? LastSupplierId,
    string? LastSupplierName,
    DateTime? LastPurchaseDate,
    decimal? LastPurchaseBaseCostYER
);

public sealed record LowStockAlertsReportDto(
    int? LocationId,
    int? CategoryId,
    bool OnlyOutOfStock,
    int TotalLowStockCount,
    int OutOfStockCount,
    PagedResult<LowStockAlertItemDto> PagedItems
);