using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using FluentValidation;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.PermissionGroups.Commands.DeactivateGroup
{
    public class DeactivateGroupHandler : IRequestHandler<DeactivateGroupCommand, ActionResponse>
    {
        private readonly IPermissionGroupRepository _repo;
        private readonly IPermissionRepository _permissionRepository;
        private readonly ICurrentUserService _user;
        public DeactivateGroupHandler(IPermissionGroupRepository repo, IPermissionRepository permissionRepository, ICurrentUserService user) {
            _repo = repo;
            _user = user;
            _permissionRepository = permissionRepository;
        }

        public async Task<ActionResponse> Handle(DeactivateGroupCommand request, CancellationToken cancellationToken)
        {
            var Permission_Group = await _repo.GetByIdAsync(request.GroupId);

            if (Permission_Group == null)
                throw new NotFoundException(nameof(PermissionGroup), request.GroupId);

            if (!Permission_Group.IsActive)
            {
                return new ActionResponse
                {
                    Success = true,
                    WasAlreadyInRequestedState = true,
                    Message = "مجموعة الصلاحيات معطلة مسبقا"
                };
            }

            bool hasActivePermissions = await _permissionRepository.HasActivePermissionsInGroupAsync(request.GroupId);

            if (hasActivePermissions)
            {
                throw new BadRequestException(
                    "لا يمكن تعطيل هذه المجموعة لأنها تحتوي على صلاحيات مفعلة. يرجى تعطيل الصلاحيات أولاً."
                );
            }

            Permission_Group.IsActive = false;
            Permission_Group.DeactivatedByUserId = _user.UserId;
            Permission_Group.DeactivatedDate = DateTime.UtcNow;
            Permission_Group.LastModified = DateTime.UtcNow; Permission_Group.UserModified = _user.UserId;

            await _repo.UpdateAsync(Permission_Group);
            await _repo.SaveChangesAsync();

            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = false,
                Message = "تم تعطيل مجموعة الصلاحيات بنجاح."
            };
        }
    }
}
