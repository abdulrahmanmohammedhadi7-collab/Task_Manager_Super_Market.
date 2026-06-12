using System;
using System.Collections.Generic;

namespace Domain.Entities;

public partial class Permission 
{
    public int PermissionId { get; set; }

    public string PermissionCode { get; set; } = null!;

    public int GroupId { get; set; }

    public string? Description { get; set; }

    public bool IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int CreatedBy { get; set; }

    public DateTime? LastModified { get; set; }

    public int UserModified { get; set; }

    public int? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedDate { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DeactivatedByUser { get; set; }

    public virtual PermissionGroup Group { get; set; } = null!;

    public virtual ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();

    public virtual User UserModifiedNavigation { get; set; } = null!;

}
