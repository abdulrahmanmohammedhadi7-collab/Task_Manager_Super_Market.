namespace API.Requests.Settings
{

  
    public sealed record UpdateSettingsRequest(IReadOnlyList<SettingUpdateItemRequest> Items);

    public sealed record SettingUpdateItemRequest(
        string SettingKey,
        string SettingValue,
        string? Description = null);
}
