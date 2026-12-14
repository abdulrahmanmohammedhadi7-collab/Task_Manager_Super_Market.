namespace Application.Features.Users.Commands.UserLogin
{
    public class LoginResponse
    {
        public string Token { get; set; } = string.Empty;
        public int ExpiresInMinutes { get; set; }
        public int UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public List<string> Permissions { get; set; } = new List<string>();
        public string[] Roles { get; set; } = [];
    }
}