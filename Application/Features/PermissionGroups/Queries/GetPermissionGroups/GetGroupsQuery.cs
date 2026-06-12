using Application.DTOs;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.PermissionGroups.Queries.GetPermissionGroups
{
    public record GetGroupsQuery(bool? IsActive) : IRequest<IReadOnlyList<PermissionGroupDto>>;
}
