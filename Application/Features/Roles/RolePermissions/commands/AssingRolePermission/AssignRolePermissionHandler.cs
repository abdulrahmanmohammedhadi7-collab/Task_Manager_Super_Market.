using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;


namespace Application.Features.Roles.RolePermissions.commands.AssingRolePermission
{
    public class AssignRolePermissionHandler : IRequestHandler<AssignRolePermissionCommand, Result<bool>>
    {
        private readonly IGenericRepository<RolePermission> _repo;
        private readonly ICurrentUserService _user;
        private readonly IGenericRepository<Role>  _roleRepository;
        private readonly IGenericRepository<Permission> _permissionRepository;

        public AssignRolePermissionHandler(IRolePermissionRepository repo, IGenericRepository<Role> roleRepository, IGenericRepository<Permission> permissionRepository  , ICurrentUserService user)
        { _repo = repo; 
            _user = user;
            _roleRepository = roleRepository;
            _permissionRepository = permissionRepository;
        }

        public async Task<Result<bool>> Handle(AssignRolePermissionCommand request, CancellationToken cancellationToken)
        {

          if(!await _roleRepository.AnyAsync(c => c.RoleId == request.RoleId && c.IsActive))
               return Result<bool>.Failure("الدور غير موجود أو معطل.");


            if(!await _permissionRepository.AnyAsync(c => c.PermissionId == request.PermissionId && c.IsActive))
               return Result<bool>.Failure("الصلاحية غير موجود أو معطل.");

            // 1. البحث عن السجل
            var existingRecord = await _repo.GetTrackedAsync(u => u.RoleId == request.RoleId && u.PermissionId == request.PermissionId);

            var adminId = _user.UserId;

            if (existingRecord != null)
            {
                // إذا كان مفعلاً
                if (existingRecord.IsActive)
                {
                    return Result<bool>.SuccessWithNote(true, true, "الصلاحية مرتبطة ومفعله بالدور مسبقا.");
                    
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

            return Result<bool>.Success(true);
        }
    }
}