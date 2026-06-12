using Application.DTOs;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Permissions.Queries.GetRolesForPermission
{
    public record GetRolesForPermissionQuery(int PermissionId) : IRequest<IReadOnlyList<RoleSummaryDto>>;
}
