using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{
    public class PermissionsByGroupIdDto
    {
        public int PermissionId { get; set; }
        public  string PermissionCode { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }
}
