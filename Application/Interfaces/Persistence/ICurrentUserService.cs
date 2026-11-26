namespace Application.Interfaces.Persistence;

public interface ICurrentUserService
{
    int UserId { get; }
    bool IsAuthenticated { get; }
    bool HasRole(string roleName);
    bool HasPermission(string permissionCode); // 👈 فحص الصلاحية من التوكن مثل "CREATE_USER"

}