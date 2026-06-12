using Application.DTOs;
using Application.Interfaces.Repositories;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Users.Queries.GetRolesForUser
{

    public class GetRolesForUserHandler : IRequestHandler<GetRolesForUserQuery, IReadOnlyList<UserRoleSummaryDto>>
    {
        private readonly IUserRoleRepository _userRoleRepo;
        public GetRolesForUserHandler(IUserRoleRepository userRoleRepo) => _userRoleRepo = userRoleRepo;

        public async Task<IReadOnlyList<UserRoleSummaryDto>> Handle(GetRolesForUserQuery request, CancellationToken cancellationToken)
        {
            return await _userRoleRepo.GetRolesForUserDtoAsync(request.UserId);
        }
    }
}
