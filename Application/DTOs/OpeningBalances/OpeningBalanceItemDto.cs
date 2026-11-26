

namespace Application.DTOs.OpeningBalances
{
    public record OpeningBalanceItemDto(
        int BalanceId,
        int? CustomerId,
        int? SupplierId,
        int CurrencyId,
        string CurrencyCode,
        decimal OriginalAmount,
        decimal PaidAmount,
        decimal RemainingAmount,
        bool IsActive,
        DateTime? CreatedAt
    );
}
