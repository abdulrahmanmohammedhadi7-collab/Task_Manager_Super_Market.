using Application.DTOs;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Roles.Queries.GetPermissionsForRole
{
    public record GetPermissionsForRoleQuery(int RoleId) : IRequest<IReadOnlyList<PermissionSummaryDto>>;
}
