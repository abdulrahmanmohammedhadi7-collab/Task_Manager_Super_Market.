

namespace Application.DTOs.Users_Roles
{
    public record UserDetailsDto(
        int UserId,
        string Username,
        bool IsActive,
        DateTime? LastLoginDate,
        int FailedLoginAttempts,
        DateTime? CreatedAt,
        int CreatedBy,
        DateTime? LastModified,
        int UserModified,
        int? DeactivatedByUserId,
        DateTime? DeactivatedDate,
        IReadOnlyList<UserRoleBriefDto> Roles
    );

    public record UserRoleBriefDto(int RoleId, string RoleName);
}
