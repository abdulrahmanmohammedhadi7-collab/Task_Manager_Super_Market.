using Application.Interfaces.Models;

namespace Application.DTOs.Reports.SalesReports;

public sealed record ProductSalesPerformanceDto(
    int ProductId,
    string ProductName,
    int CategoryId,
    string CategoryName,
    decimal SoldBaseQuantity,
    decimal FreeBaseQuantity,
    decimal ReturnedGoodBaseQuantity,
    decimal ReturnedDamagedBaseQuantity,
    decimal NetSoldBaseQuantity,
    decimal GrossSalesBeforeTaxYER,
    decimal TotalDiscountsYER,
    decimal ReturnsBeforeTaxYER,
    decimal NetSalesBeforeTaxYER,
    decimal NetCostYER,
    decimal GrossProfitYER,
    decimal ProfitMarginPercent,
    decimal SalesSharePercent
);

public sealed record SalesByProductReportDto(
    DateTime FromDate,
    DateTime ToDate,
    int? LocationId,
    int? CategoryId,
    string SortBy,
    int TotalProductsSoldCount,
    decimal TotalNetSalesBeforeTaxYER,
    decimal TotalNetCostYER,
    decimal TotalGrossProfitYER,
    decimal OverallProfitMarginPercent,
    PagedResult<ProductSalesPerformanceDto> PagedItems
);

public sealed record CategorySalesPerformanceDto(
    int CategoryId,
    string CategoryName,
    int DistinctProductsSoldCount,
    decimal NetSoldBaseQuantity,
    decimal GrossSalesBeforeTaxYER,
    decimal ReturnsBeforeTaxYER,
    decimal NetSalesBeforeTaxYER,
    decimal NetCostYER,
    decimal GrossProfitYER,
    decimal ProfitMarginPercent,
    decimal SalesSharePercent
);

public sealed record SalesByCategoryReportDto(
    DateTime FromDate,
    DateTime ToDate,
    int? LocationId,
    string SortBy,
    decimal TotalNetSalesBeforeTaxYER,
    decimal TotalNetCostYER,
    decimal TotalGrossProfitYER,
    decimal OverallProfitMarginPercent,
    IReadOnlyList<CategorySalesPerformanceDto> Categories
);