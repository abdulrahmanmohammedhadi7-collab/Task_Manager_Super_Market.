namespace API.Requests.Roles
{
    public sealed record UpdateRoleRequest(string RoleName, IReadOnlyList<int> PermissionIds);

}