using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{
    public class UserDetalisDto
    {
        public int UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public DateTime? LastLoginDate { get; set; }
        public int FailedLoginAttempts { get; set; }

        public DateTime? CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime? LastModified { get; set; }
        public int UserModified { get; set; }
        public int? DeactivatedByUserId { get; set; }
        public DateTime? DeactivatedDate { get; set; }
    }
}
