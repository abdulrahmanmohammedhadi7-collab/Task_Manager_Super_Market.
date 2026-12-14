using Application.DTOs.Reports.OperationalReports;
using Application.DTOs.Reports.SalesReports;
using Application.DTOs.Reports.StatementsReport;

namespace Application.Interfaces.Persistence;

public interface IReportsRepository
{
    Task<SalesSummaryReportDto> GetSalesSummaryAsync(
        DateTime fromDate,
        DateTime toDate,
        string groupBy,
        int? locationId,
        int? cashierUserId,
        CancellationToken cancellationToken = default);

    Task<SalesByProductReportDto> GetSalesByProductAsync(
        DateTime fromDate,
        DateTime toDate,
        int? locationId,
        int? categoryId,
        string? searchTerm,
        string sortBy,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<SalesByCategoryReportDto> GetSalesByCategoryAsync(
        DateTime fromDate,
        DateTime toDate,
        int? locationId,
        string sortBy,
        CancellationToken cancellationToken = default);

    Task<ProfitAndLossReportDto> GetProfitAndLossAsync(
        DateTime fromDate,
        DateTime toDate,
        int? locationId,
        CancellationToken cancellationToken = default);

    Task<CustomerStatementReportDto?> GetCustomerStatementAsync(
        int customerId,
        DateTime fromDate,
        DateTime toDate,
        CancellationToken cancellationToken = default);

    Task<SupplierStatementReportDto?> GetSupplierStatementAsync(
        int supplierId,
        int? currencyId,
        DateTime fromDate,
        DateTime toDate,
        CancellationToken cancellationToken = default);

    Task<AccountStatementReportDto?> GetAccountStatementAsync(
        int accountId,
        DateTime fromDate,
        DateTime toDate,
        CancellationToken cancellationToken = default);

    Task<CashierVarianceReportDto> GetCashierVarianceAsync(
        DateTime fromDate,
        DateTime toDate,
        int? locationId,
        int? cashierUserId,
        bool onlyWithVariance,
        CancellationToken cancellationToken = default);

    Task<AuditVoidsAndReturnsReportDto> GetAuditVoidsAndReturnsAsync(
        DateTime fromDate,
        DateTime toDate,
        int? locationId,
        int? userId,
        string category,
        CancellationToken cancellationToken = default);

    Task<ExpiryAlertsReportDto> GetExpiryAlertsAsync(
        int daysAhead,
        int? locationId,
        bool onlyInStock,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<LowStockAlertsReportDto> GetLowStockAlertsAsync(
        int? locationId,
        int? categoryId,
        bool onlyOutOfStock,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);
}