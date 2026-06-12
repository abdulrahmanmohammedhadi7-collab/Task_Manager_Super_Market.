using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Roles.Queries.GetUsers_InRole
{
    public class GetUsersInRoleHandler : IRequestHandler<GetUsersInRoleQuery, IReadOnlyList<UserInRoleDto>>
    {
        private readonly IUserRoleRepository _userRoleRepo;
        private readonly IRoleRepository _roleRepo;

        public GetUsersInRoleHandler(IUserRoleRepository userRoleRepo, IRoleRepository roleRepo)
        {
            _userRoleRepo = userRoleRepo;
            _roleRepo = roleRepo;
        }

        public async Task<IReadOnlyList<UserInRoleDto>> Handle(GetUsersInRoleQuery request, CancellationToken cancellationToken)
        {
            bool roleExists = await _roleRepo.AnyAsync(c => c.RoleId == request.RoleId && c.IsActive);
            if (!roleExists)
                throw new NotFoundException(nameof(Role), request.RoleId);

            return await _userRoleRepo.GetUsersInRoleDtoAsync(request.RoleId);
        }
    }
}
