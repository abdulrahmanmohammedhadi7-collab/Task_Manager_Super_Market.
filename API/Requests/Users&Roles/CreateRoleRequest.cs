namespace API.Requests.Roles
{
    public sealed record CreateRoleRequest(string RoleName, IReadOnlyList<int> PermissionIds);

}