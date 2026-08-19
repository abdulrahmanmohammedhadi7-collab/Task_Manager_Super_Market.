using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;


namespace Application.Features.Users.UserRoles.Commands.AssignUserRole
{
    public class AssignUserRoleCommandHandler : IRequestHandler<AssignUserRoleCommand, Result<bool>>
    {
        private readonly IGenericRepository<UserRole> _userRoleRepository;
        private readonly ICurrentUserService _currentUserService;
        private readonly IGenericRepository<User> _userRepository;
        private readonly IGenericRepository<Role> _roleRepository;

        public AssignUserRoleCommandHandler(IGenericRepository<UserRole> userRoleRepository, IGenericRepository<Role> roleRepository, IGenericRepository<User> userRepository, ICurrentUserService currentUserService)
        {
            _userRoleRepository = userRoleRepository;
            _currentUserService = currentUserService;
            _userRepository = userRepository;
            _roleRepository = roleRepository;
        }


        public async Task<Result<bool>> Handle(AssignUserRoleCommand request, CancellationToken cancellationToken)
        {
            // 1. فحص المستخدم والدور
            if (!await _userRepository.AnyAsync(c => c.UserId == request.UserId && c.IsActive))
                return Result<bool>.Failure("المستخدم غير موجود أو معطل.");

            if (!await _roleRepository.AnyAsync(c => c.RoleId == request.RoleId && c.IsActive))
                 return Result<bool>.Failure("الدور غير موجود أو معطل.");

            // 2. البحث عن الربط (Tracked)
            var userRole = await _userRoleRepository.GetTrackedAsync(u => u.UserId == request.UserId && u.RoleId == request.RoleId);

            int adminId = _currentUserService.UserId;

            if (userRole != null)
            {
                if (userRole.IsActive)
                    return Result<bool>.SuccessWithNote(true, true, "الدور مرتبط بالمستخدم ومفعل بالفعل.");

                   
                // إعادة التفعيل (Soft Undelete)
                userRole.IsActive = true;
                userRole.DeactivatedByUserId = null;
                userRole.DeactivatedDate = null;
                userRole.LastModified = DateTime.UtcNow;
                userRole.UserModified = adminId;
                await _userRoleRepository.UpdateAsync(userRole);
            }
            else
            {
                // إنشاء ربط جديد
                var newUserRole = new UserRole
                {
                    UserId = request.UserId,
                    RoleId = request.RoleId,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = adminId,
                    LastModified = DateTime.UtcNow,
                    UserModified = adminId
                };
                await _userRoleRepository.AddAsync(newUserRole);
            }

            await _userRoleRepository.SaveChangesAsync();

            return Result<bool>.Success(true);

        }
    }
}