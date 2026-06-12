using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Permissions.Commands.UpdatePermission
{
    public class UpdatePermissionHandler : IRequestHandler<UpdatePermissionCommand, bool>
    {
        private readonly IPermissionRepository _repo;
        private readonly ICurrentUserService _user;
        private readonly IPermissionGroupRepository _groupRepository;

        public UpdatePermissionHandler(
            IPermissionRepository repo, IPermissionGroupRepository permissionGroup,
            ICurrentUserService user)
        {
            _repo = repo;
            _user = user;
            _groupRepository = permissionGroup;
        }

        public async Task<bool> Handle(
            UpdatePermissionCommand request,
            CancellationToken cancellationToken)
        {
            var permission = await _repo.GetByIdAsync(request.PermissionId);

            if (permission == null)
            {
                throw new NotFoundException(nameof(Permission),request.PermissionId);
            }

            if (!permission.IsActive)
            {
                throw new BadRequestException(
                    "لا يمكن تعديل صلاحية غير نشطة. قم بتفعيلها أولاً."
                );
            }

            bool isGroupActive = await _groupRepository.AnyAsync(c => c.GroupId == request.GroupId && c.IsActive);

            if (!permission.IsActive)
            {
                throw new BadRequestException(
                    "لا يمكن تعديل صلاحية غير نشطة. قم بتفعيلها أولاً."
                );
            }

            permission.PermissionCode = request.PermissionCode.Trim();
            permission.GroupId = request.GroupId;
            permission.Description = request.Description?.Trim();

            permission.LastModified = DateTime.UtcNow;
            permission.UserModified = _user.UserId;

            await _repo.UpdateAsync(permission);
            await _repo.SaveChangesAsync();

            return true;
        }
    }
}
