namespace API.Requests.Users
{
    public sealed record UpdateUserRequest(string Username, IReadOnlyList<int> RoleIds);

}