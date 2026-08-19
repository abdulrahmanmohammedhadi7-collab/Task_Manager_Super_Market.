

namespace Application.DTOs
{
   public class PermissionGroupWithPermissionsDto
    {
        public int GroupId { get; set; }
        public string GroupName { get; set; } = string.Empty;
        public List<PermissionItemDto> Permissions { get; set; } = new List<PermissionItemDto>();
    }
}
