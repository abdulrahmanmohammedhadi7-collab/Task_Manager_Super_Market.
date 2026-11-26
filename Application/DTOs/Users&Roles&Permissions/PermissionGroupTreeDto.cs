

namespace Application.DTOs.Users_Roles_Permissions
{
    public record PermissionItemDto(int PermissionId, string PermissionCode, string? Description);

    public record PermissionGroupTreeDto(
        int GroupId,
        string GroupName,
        int DisplayOrder,
        IReadOnlyList<PermissionItemDto> Permissions
    );
}
