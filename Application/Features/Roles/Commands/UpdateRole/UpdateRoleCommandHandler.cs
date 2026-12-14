using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Roles.Commands.UpdateRole
{
    public class UpdateRoleCommandHandler : IRequestHandler<UpdateRoleCommand, Result<bool>>
    {
        private readonly IGenericRepository<Role> _roleRepo;
        private readonly IGenericRepository<Permission> _permissionRepo;
        private readonly IGenericRepository<RolePermission> _rolePermRepo;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeProvider _dateTime;
        private readonly IUnitOfWork _unitOfWork;

        public UpdateRoleCommandHandler(
            IGenericRepository<Role> roleRepo,
            IGenericRepository<Permission> permissionRepo,
            IGenericRepository<RolePermission> rolePermRepo,
            ICurrentUserService currentUser,
            IDateTimeProvider dateTime,
            IUnitOfWork unitOfWork)
        {
            _roleRepo = roleRepo;
            _permissionRepo = permissionRepo;
            _rolePermRepo = rolePermRepo;
            _currentUser = currentUser;
            _dateTime = dateTime;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<bool>> Handle(UpdateRoleCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var role = await _roleRepo.GetByIdAsync(request.RoleId);
            if (role == null)
                return Result<bool>.Failure("الدور الوظيفي المطلوب غير موجود.", 404);

            if (!role.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل دور معطّل. يرجى تفعيله أولاً.", 400);

            // ✅ إصلاح أمني: حماية الدور الأساسي (IsSystem) بالكامل (اسمه وصلاحياته) من التعديل
            if (role.IsSystem)
                return Result<bool>.Failure("لا يمكن تعديل اسم أو صلاحيات دور أساسي محمي في النظام.", 400);

            string cleanName = request.RoleName.Trim();

            var requestedPermIds = request.PermissionIds.Distinct().ToList();
            var activePerms = await _permissionRepo.GetAllAsync(
                selector: p => p.PermissionId,
                predicate: p => requestedPermIds.Contains(p.PermissionId) && p.IsActive);

            if (activePerms.Count != requestedPermIds.Count)
                return Result<bool>.Failure("إحدى الصلاحيات المختارة غير موجودة أو معطّلة.", 400);

            var existingRolePerms = await _rolePermRepo.GetListTrackedAsync(rp => rp.RoleId == role.RoleId);
            var requestedSet = requestedPermIds.ToHashSet();
            var existingMap = existingRolePerms.ToDictionary(rp => rp.PermissionId);

            DateTime now = _dateTime.Now;

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                role.RoleName = cleanName;
                role.LastModified = now;
                role.UserModified = adminId;

                foreach (var existing in existingRolePerms)
                {
                    if (requestedSet.Contains(existing.PermissionId))
                    {
                        if (!existing.IsActive)
                        {
                            existing.IsActive = true;
                            existing.DeactivatedByUserId = null;
                            existing.DeactivatedDate = null;
                            existing.LastModified = now;
                            existing.UserModified = adminId;
                        }
                    }
                    else if (existing.IsActive)
                    {
                        existing.IsActive = false;
                        existing.DeactivatedByUserId = adminId;
                        existing.DeactivatedDate = now;
                        existing.LastModified = now;
                        existing.UserModified = adminId;
                    }
                }

                foreach (int permId in requestedPermIds)
                {
                    if (!existingMap.ContainsKey(permId))
                    {
                        await _rolePermRepo.AddAsync(new RolePermission
                        {
                            RoleId = role.RoleId,
                            PermissionId = permId,
                            IsActive = true,
                            CreatedAt = now,
                            CreatedBy = adminId,
                            LastModified = now,
                            UserModified = adminId
                        });
                    }
                }

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<bool>.Success(true, 200, "تم تحديث الدور الوظيفي وصلاحياته بنجاح.");
            }
            catch (Exception ex)
            {
                // ✅ حماية التراجع من إخفاء الخطأ الأصلي
                try
                {
                    await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                }
                catch
                {
                    // تجاهل خطأ التراجع لإظهار الخطأ الأصلي
                }

                return Result<bool>.Failure($"حدث خطأ داخلي أثناء تحديث الدور: {ex.Message}", 500);
            }
        }
    }
}