using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{
    public class PermissionDetalisDto
    {
        public int PermissionId { get; set; }
        public string PermissionCode { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int GroupId { get; set; }
        public bool IsActive { get; set; }
        public DateTime? CreatedAt { get; set; }
        public int  CreatedBy { get; set; }
        public DateTime? LastModified {  get; set; }
        public int UserModified { get; set; }
        public int? DeactivatedByUserID { get; set; }
        public DateTime? DeactivatedDate { get; set; }

    }
}
