using Application.DTOs;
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
    public class RevokeRolePermissionHandler : IRequestHandler<RevokeRolePermissionCommand, ActionResponse>
    {
        private readonly IRolePermissionRepository _repo;
        private readonly ICurrentUserService _user;

        public RevokeRolePermissionHandler(IRolePermissionRepository repo, ICurrentUserService user)
        { _repo = repo; _user = user; }

        public async Task<ActionResponse> Handle(RevokeRolePermissionCommand request, CancellationToken cancellationToken)
        {
            var Recored = await _repo.GetRolePermissionAsync(request.RoleId, request.PermissionId);

            if (Recored == null)
                throw new NotFoundException(nameof(RolePermission), request.RoleId, request.PermissionId );

            if (!Recored.IsActive)
            {
                return new ActionResponse
                {
                    Success = true,
                    WasAlreadyInRequestedState = true,
                    Message = "تم سحب الصلاحية من الدور مسبقا."
                };


            }


            Recored.IsActive = false;
            Recored.DeactivatedByUserId = _user.UserId;
            Recored.DeactivatedDate = DateTime.UtcNow;
            Recored.LastModified = DateTime.UtcNow;
            Recored.UserModified = _user.UserId;

            await _repo.UpdateAsync(Recored);
            await _repo.SaveChangesAsync();

            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = false,
                Message = "تم سحب الصلاحية من الدور بنجاح"
            };

        }
    }
}