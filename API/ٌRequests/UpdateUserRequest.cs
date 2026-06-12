namespace API.Requests.Users
{
    public class UpdateUserRequest
    {
        public int UserIdToUpdate { get; set; }
        public string Username { get; set; } = string.Empty;
    }
}