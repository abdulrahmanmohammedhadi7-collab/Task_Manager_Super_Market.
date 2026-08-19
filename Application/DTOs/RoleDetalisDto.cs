

namespace Application.DTOs
{
    public class RoleDetalisDto
    {
        public int RoleId { get; set; }
        public string RoleName { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public DateTime? CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime? LastModified { get; set; }
        public int UserModified { get; set; }
        public int? DeactivatedByUserId { get; set; }
        public DateTime? DeactivatedDate { get; set; }

        public IReadOnlyList<UserInRoleDto>? Users { get; set; }
    }
}
