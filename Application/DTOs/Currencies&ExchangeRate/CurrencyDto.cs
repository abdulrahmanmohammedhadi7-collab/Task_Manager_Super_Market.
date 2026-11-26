namespace Application.DTOs.Currencies
{
    public record CurrencyDto(
        int CurrencyId,
        string CurrencyCode,
        string CurrencyName,
        string? Symbol,
        bool IsBase,
        bool IsActive
    );
}
