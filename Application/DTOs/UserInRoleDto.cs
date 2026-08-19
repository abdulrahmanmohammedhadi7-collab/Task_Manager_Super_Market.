
namespace Application.DTOs
{

    public class UserInRoleDto
    {
        public int UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public DateTime? AssignedAt { get; set; }
    }
}
