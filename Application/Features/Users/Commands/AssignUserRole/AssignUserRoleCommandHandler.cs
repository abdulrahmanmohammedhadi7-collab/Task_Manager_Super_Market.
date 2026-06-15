using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;


namespace Application.Features.Users.Commands.AssignUserRole
{
    public class AssignUserRoleCommandHandler : IRequestHandler<AssignUserRoleCommand, ActionResponse>
    {
        private readonly IUserRoleRepository _userRoleRepository;
        private readonly ICurrentUserService _currentUserService;
        private readonly IUserRepository _userRepository;
        private readonly IRoleRepository _roleRepository;

        public AssignUserRoleCommandHandler(IUserRoleRepository userRoleRepository, IRoleRepository roleRepository, IUserRepository userRepository, ICurrentUserService currentUserService)
        {
            _userRoleRepository = userRoleRepository;
            _currentUserService = currentUserService;
            _userRepository = userRepository;
            _roleRepository = roleRepository;
        }


        public async Task<ActionResponse> Handle(AssignUserRoleCommand request, CancellationToken cancellationToken)
        {
            // 1. فحص المستخدم والدور
            if (!await _userRepository.AnyAsync(c => c.UserId == request.UserId && c.IsActive))
                throw new BadRequestException("المستخدم غير موجود أو معطل.");

            if (!await _roleRepository.AnyAsync(c => c.RoleId == request.RoleId && c.IsActive))
                throw new BadRequestException("الدور غير موجود أو معطل.");

            // 2. البحث عن الربط (Tracked)
            var userRole = await _userRoleRepository.GetUserRoleAsync(request.UserId, request.RoleId);

            int adminId = _currentUserService.UserId;

            if (userRole != null)
            {
                if (userRole.IsActive)
                {
                    return new ActionResponse
                    {
                        Success = true,
                        WasAlreadyInRequestedState = true,
                        Message = "الدور مرتبط بالمستخدم ومفعل بالفعل."
                    };
                }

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

            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = false,
                Message = "تم ربط الدور بالمستخدم بنجاح"

            };

        }
    }
}