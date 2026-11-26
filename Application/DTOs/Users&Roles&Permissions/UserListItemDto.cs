

namespace Application.DTOs.Users_Roles
{
    public record UserListItemDto(
        int UserId,
        string Username,
        bool IsActive,
        DateTime? LastLoginDate,
        int FailedLoginAttempts,
        IReadOnlyList<UserRoleBriefDto> Roles
    );
}
