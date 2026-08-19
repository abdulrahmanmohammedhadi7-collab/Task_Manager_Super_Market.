
namespace Application.DTOs
{
    public class PermissionItemDto
    {
        public int PermissionId { get; set; }
        public string PermissionCode { get; set; } = string.Empty;
        public string? Description { get; set; } = string.Empty;
    }

}
