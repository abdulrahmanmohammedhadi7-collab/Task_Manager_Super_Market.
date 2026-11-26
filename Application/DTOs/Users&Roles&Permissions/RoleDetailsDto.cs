

namespace Application.DTOs.Users_Roles
{
    public record RoleDetailsDto(
        int RoleId,
        string RoleName,
        bool IsSystem,
        bool IsActive,
        IReadOnlyList<int> ActivePermissionIds // لتعليم الـ Checkboxes في شاشة التعديل
    );
}
