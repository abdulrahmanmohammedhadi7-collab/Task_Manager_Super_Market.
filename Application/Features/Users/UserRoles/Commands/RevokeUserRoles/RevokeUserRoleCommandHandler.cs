using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;


namespace Application.Features.Users.UserRoles.Commands.RevokeUserRoles
{
    public class RevokeUserRoleCommandHandler : IRequestHandler<RevokeUserRoleCommand, Result<bool>>
    {
        private readonly IGenericRepository<UserRole> _userRoleRepository;
        private readonly ICurrentUserService _currentUserService;

        public RevokeUserRoleCommandHandler(IGenericRepository<UserRole> userRoleRepository, ICurrentUserService currentUserService)
        {
            _userRoleRepository = userRoleRepository;
            _currentUserService = currentUserService;
        }

        public async Task<Result<bool>> Handle(RevokeUserRoleCommand request, CancellationToken cancellationToken)
        {

            var userRole = await _userRoleRepository.GetTrackedAsync(u => u.UserId == request.UserId && u.RoleId == request.RoleId);



            if (userRole == null)
                return Result<bool>.Failure("لا يمكن سحب الدور من المستخدم لانه غير موجود", 404);

            if (!userRole.IsActive)
                return Result<bool>.SuccessWithNote(true, true, "تم سحب ربط هذا الدور بالمستخدم مسبقا.");
                 
                
            var adminId = _currentUserService.UserId;

            userRole.IsActive = false;
            userRole.DeactivatedByUserId = adminId;
            userRole.DeactivatedDate = DateTime.UtcNow;

            userRole.LastModified = DateTime.UtcNow;
            userRole.UserModified = adminId;

            await _userRoleRepository.UpdateAsync(userRole);
            await _userRoleRepository.SaveChangesAsync();

            return Result<bool>.Success(true);
        }
    }
}