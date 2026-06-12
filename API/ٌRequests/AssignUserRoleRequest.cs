namespace API.Requests.UserRoles
{
    public class AssignUserRoleRequest
    {
        public int UserId { get; set; }
        public int RoleId { get; set; }
    }
}