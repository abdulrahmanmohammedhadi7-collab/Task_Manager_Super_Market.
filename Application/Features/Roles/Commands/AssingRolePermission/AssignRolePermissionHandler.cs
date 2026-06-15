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
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Roles.Commands.AssingRolePermission
{
    public class AssignRolePermissionHandler : IRequestHandler<AssignRolePermissionCommand, ActionResponse>
    {
        private readonly IRolePermissionRepository _repo;
        private readonly ICurrentUserService _user;
        private readonly IRoleRepository _roleRepository;
        private readonly IPermissionRepository _permissionRepository;

        public AssignRolePermissionHandler(IRolePermissionRepository repo, IRoleRepository roleRepository, IPermissionRepository permissionRepository  , ICurrentUserService user)
        { _repo = repo; 
            _user = user;
            _roleRepository = roleRepository;
            _permissionRepository = permissionRepository;
        }

        public async Task<ActionResponse> Handle(AssignRolePermissionCommand request, CancellationToken cancellationToken)
        {

          if(!await _roleRepository.AnyAsync(c => c.RoleId == request.RoleId && c.IsActive))
                throw new BadRequestException("الدور غير موجود أو معطل.");


            if(!await _permissionRepository.AnyAsync(c => c.PermissionId == request.PermissionId && c.IsActive))
                throw new BadRequestException("الصلاحية غير موجود أو معطل.");

            // 1. البحث عن السجل
            var existingRecord = await _repo.GetRolePermissionAsync(request.RoleId, request.PermissionId);

            var adminId = _user.UserId;

            if (existingRecord != null)
            {
                // إذا كان مفعلاً
                if (existingRecord.IsActive)
                {
                    return new ActionResponse
                    {
                        Success = true,
                        WasAlreadyInRequestedState = true,
                        Message = "الصلاحية مرتبطة ومفعله بالدور مسبقا."
                    };
                }

                // إعادة تفعيل (Reactivate)
                existingRecord.IsActive = true;
                existingRecord.DeactivatedByUserId = null;
                existingRecord.DeactivatedDate = null;
                existingRecord.LastModified = DateTime.UtcNow;
                existingRecord.UserModified = adminId;

                await _repo.UpdateAsync(existingRecord);
            }

            else
            {

                // 2. ربط جديد
                var newRecord = new RolePermission
                {
                    RoleId = request.RoleId,
                    PermissionId = request.PermissionId,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = adminId,
                    LastModified = DateTime.UtcNow,
                    UserModified = adminId
                };

                await _repo.AddAsync(newRecord);

            }
            await _repo.SaveChangesAsync();

            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = false,
                Message = "تم ربط الصلاحية بالدور بنجاح."
            };
        }
    }
}