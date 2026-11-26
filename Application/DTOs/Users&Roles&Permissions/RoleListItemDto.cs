

namespace Application.DTOs.Users_Roles
{
    public record RoleListItemDto(
        int RoleId,
        string RoleName,
        bool IsSystem,
        bool IsActive,
        int ActiveUsersCount,
        int ActivePermissionsCount
    );
}
