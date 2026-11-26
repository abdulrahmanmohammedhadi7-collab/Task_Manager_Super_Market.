

namespace Application.DTOs.Settings
{
    public record SettingItemDto(
        int SettingId,
        string SettingGroup,
        string SettingKey,
        string SettingValue,
        string DataType,
        string? Description,
        bool IsSystem,
        DateTime? LastModified
    );
}
