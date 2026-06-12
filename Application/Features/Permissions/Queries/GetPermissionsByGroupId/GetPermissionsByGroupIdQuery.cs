using Application.DTOs;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Permissions.Queries.GetPermissionsByGroupId
{
    public record GetPermissionsByGroupIdQuery(int GroupId) : IRequest<IReadOnlyList<PermissionsByGroupIdDto>>;
}
