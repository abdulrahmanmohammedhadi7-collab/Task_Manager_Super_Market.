using Application.Interfaces.Models;

namespace Application.DTOs.Reports.OperationalReports;

public sealed record ExpiryAlertItemDto(
    int PurchaseDetailId,
    int PurchaseInvoiceId,
    string InvoiceNumber,
    int SupplierId,
    string SupplierName,
    int LocationId,
    string LocationName,
    int ProductId,
    string ProductName,
    string UnitName,
    DateOnly ExpiryDate,
    int DaysRemaining,             // سالب أو صفر = منتهي فعلاً
    string AlertStatus,            // EXPIRED, CRITICAL, WARNING
    decimal PurchasedBaseQuantity,
    decimal CurrentLocationStockBaseQty,
    decimal BaseUnitCostYER,
    decimal AtRiskCostValueYER
);

public sealed record ExpiryAlertsReportDto(
    DateOnly AsOfDate,
    int DaysAhead,
    int? LocationId,
    bool OnlyInStock,
    int ExpiredCount,
    int CriticalCount,
    int WarningCount,
    decimal TotalAtRiskCostValueYER,
    PagedResult<ExpiryAlertItemDto> PagedItems
);