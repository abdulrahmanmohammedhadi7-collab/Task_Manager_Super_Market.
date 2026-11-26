namespace API.Requests.Users
{
    public sealed record CreateUserRequest(string Username, string Password, IReadOnlyList<int> RoleIds);

}