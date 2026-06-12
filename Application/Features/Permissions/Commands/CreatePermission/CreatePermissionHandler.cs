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

namespace Application.Features.Permissions.Commands.CreatePermission
{
    public class CreatePermissionHandler : IRequestHandler<CreatePermissionCommand, int>
    {
        private readonly IPermissionRepository _repo;
        private readonly ICurrentUserService _user;
        private readonly IPermissionGroupRepository _permissionGroupRepo;
        public CreatePermissionHandler(IPermissionRepository repo, IPermissionGroupRepository permissionGroup, ICurrentUserService user)
        { _repo = repo;
          _user = user;
            _permissionGroupRepo = permissionGroup;
        }

        public async Task<int> Handle(CreatePermissionCommand request, CancellationToken cancellationToken)
        {
            bool isGroupActive = await _permissionGroupRepo.AnyAsync(c => c.GroupId == request.GroupId && c.IsActive);

            if (!isGroupActive)
            {
                throw new BadRequestException(
                    "لا يمكن إنشاء صلاحية لأن المجموعة غير موجودة أو غير نشطة."
                );
            }


            var NewPermission = new Permission
            {
                PermissionCode = request.PermissionCode.Trim(),
                GroupId = request.GroupId,
                Description = request.Description?.Trim(),
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = _user.UserId
            };

           // GroupId غير موجود اذا كان (ForeignKeyViolationException)
            await _repo.AddAsync(NewPermission);
            await _repo.SaveChangesAsync();

            return NewPermission.PermissionId;
        }
    }
}
