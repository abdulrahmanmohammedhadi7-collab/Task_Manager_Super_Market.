using Application.DTOs;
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

namespace Application.Features.Permissions.Commands.DeactivatePermission
{
    public class DeactivatePermissionHandler : IRequestHandler<DeactivatePermissionCommand, ActionResponse>
    {
        private readonly IPermissionRepository _repo;
        private readonly IRolePermissionRepository _rolePermissionRepository;
        private readonly ICurrentUserService _user;

        public DeactivatePermissionHandler(IPermissionRepository repo, ICurrentUserService user, IRolePermissionRepository rolePermission)
        { 
            _repo = repo;
            _user = user;
            _rolePermissionRepository = rolePermission;
        }

        public async Task<ActionResponse> Handle(DeactivatePermissionCommand request, CancellationToken cancellationToken)
        {
            var permission = await _repo.GetByIdAsync(request.PermissionId); 

            if (permission == null)
                throw new NotFoundException(nameof(Permission), request.PermissionId);

            if (!permission.IsActive)
            {
                return new ActionResponse
                {
                    Success = true,
                    WasAlreadyInRequestedState = true,
                    Message = "الصلاحية معطلة مسبقا."
                };

            }


            bool isInUse = await _rolePermissionRepository.IsPermissionInUseAsync(request.PermissionId);

            if (isInUse)
            {
                throw new BadRequestException(
                    "لا يمكن إيقاف هذه الصلاحية لأنها مرتبطة بأدوار نشطة. قم بإلغاء الربط أولاً."
                );
            }

            permission.IsActive = false;
            permission.DeactivatedByUserId = _user.UserId;
            permission.DeactivatedDate = DateTime.UtcNow;
            permission.LastModified = DateTime.UtcNow;
            permission.UserModified = _user.UserId;

            await _repo.UpdateAsync(permission);
            await _repo.SaveChangesAsync();


            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = false,
                Message = "تم تعطيل الصلاحية بنجاح."
            };
        }
    }
}
