using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Roles.Commands.CreateRole
{

    public class CreateRoleCommandHandler : IRequestHandler<CreateRoleCommand, Result<int>>
    {
        private readonly IGenericRepository<Role> _roleRepo;
        private readonly IGenericRepository<Permission> _permissionRepo;
        private readonly IGenericRepository<RolePermission> _rolePermRepo;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeProvider _dateTime;
        private readonly IUnitOfWork _unitOfWork;

        public CreateRoleCommandHandler(IGenericRepository<Role> roleRepo,IGenericRepository<Permission> permissionRepo,
            IGenericRepository<RolePermission> rolePermRepo,ICurrentUserService currentUser,
            IDateTimeProvider dateTime,IUnitOfWork unitOfWork)
        {
            _roleRepo = roleRepo;
            _permissionRepo = permissionRepo;
            _rolePermRepo = rolePermRepo;
            _currentUser = currentUser;
            _dateTime = dateTime;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<int>> Handle(CreateRoleCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<int>.Failure("بيانات المستخدم غير صالحة.", 401);

            var requestedPermIds = request.PermissionIds.Distinct().ToList();
            var activePerms = await _permissionRepo.GetAllAsync(
                selector: p => p.PermissionId,
                predicate: p => requestedPermIds.Contains(p.PermissionId) && p.IsActive);

            if (activePerms.Count != requestedPermIds.Count)
                return Result<int>.Failure("إحدى الصلاحيات المختارة غير موجودة أو معطّلة.", 400);

            DateTime now = _dateTime.Now;

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                var role = new Role
                {
                    RoleName = request.RoleName.Trim(),
                    IsSystem = false,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = adminId,
                    LastModified = now,
                    UserModified = adminId
                };

                await _roleRepo.AddAsync(role);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                foreach (int permId in requestedPermIds)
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

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<int>.Success(role.RoleId, 201, "تم إنشاء الدور الوظيفي وربط صلاحياته بنجاح.");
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

                return Result<int>.Failure($"حدث خطأ داخلي أثناء إنشاء الدور: {ex.Message}", 500);
            }
        }
    }
}
    
