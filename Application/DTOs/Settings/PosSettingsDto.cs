

namespace Application.DTOs.Settings
{
    public record PosSettingsDto(
        string StoreName,
        string StorePhone,
        string StoreAddress,
        string ReceiptFooter,
        int MaxReturnDays,
        bool EnableRounding100,
        bool BlindShiftClose
    );
}
