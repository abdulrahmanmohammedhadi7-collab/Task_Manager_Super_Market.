using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Roles.Commands.RevokeRolePermission
{
    public class RevokeRolePermissionHandler : IRequestHandler<RevokeRolePermissionCommand, bool>
    {
        private readonly IRolePermissionRepository _repo;
        private readonly ICurrentUserService _user;

        public RevokeRolePermissionHandler(IRolePermissionRepository repo, ICurrentUserService user)
        { _repo = repo; _user = user; }

        public async Task<bool> Handle(RevokeRolePermissionCommand request, CancellationToken cancellationToken)
        {
            var Recored = await _repo.GetRolePermissionAsync(request.RoleId, request.PermissionId);

            if (Recored == null)
                throw new NotFoundException(nameof(RolePermission), request.RoleId, request.PermissionId );

            if (!Recored.IsActive)
                throw new BadRequestException( "تم سحب هذه الصلاحية من الدور مسبقاً.");


            Recored.IsActive = false;
            Recored.DeactivatedByUserId = _user.UserId;
            Recored.DeactivatedDate = DateTime.UtcNow;
            Recored.LastModified = DateTime.UtcNow;
            Recored.UserModified = _user.UserId;

            await _repo.UpdateAsync(Recored);
            await _repo.SaveChangesAsync();

            return true;
        }
    }
}