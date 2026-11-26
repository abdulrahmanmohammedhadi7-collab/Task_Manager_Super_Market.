namespace Application.DTOs.Suppliers;

public record SupplierDetailsDto(
    int SupplierId,
    string Name,
    string? Phone,
    string? Notes,
    bool IsActive,
    string DefaultCurrencyName,
    int DefaultCurrencyId,
    SupplierBalanceDto[] Balances,
    int CreatedBy,
    DateTime CreatedAt,
    DateTime? LastModified,
    int UserModified,
    int? DeactivatedByUserId,
    DateTime? DeactivatedDate
);

public record SupplierBalanceDto(
    int CurrencyId,
    string CurrencyCode,
    string? Symbol,
    decimal OpeningBalance,
    decimal TotalPurchases,
    decimal TotalPayments,
    decimal NetBalance
);