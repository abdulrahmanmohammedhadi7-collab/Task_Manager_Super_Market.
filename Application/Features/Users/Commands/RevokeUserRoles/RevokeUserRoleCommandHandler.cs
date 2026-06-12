using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;


namespace Application.Features.Users.Commands.RevokeUserRoles
{
    public class RevokeUserRoleCommandHandler : IRequestHandler<RevokeUserRoleCommand, bool>
    {
        private readonly IUserRoleRepository _userRoleRepository;
        private readonly ICurrentUserService _currentUserService;

        public RevokeUserRoleCommandHandler(IUserRoleRepository userRoleRepository, ICurrentUserService currentUserService)
        {
            _userRoleRepository = userRoleRepository;
            _currentUserService = currentUserService;
        }

        public async Task<bool> Handle(RevokeUserRoleCommand request, CancellationToken cancellationToken)
        {
          
            var userRole = await _userRoleRepository.GetUserRoleAsync(request.UserId, request.RoleId);

            
            if (userRole == null)
                throw new NotFoundException(nameof(UserRole), request.RoleId, request.UserId);

            if (!userRole.IsActive)
            {
                throw new BadRequestException(
                    "تم إلغاء ربط هذا الدور بالمستخدم مسبقاً."
                );
            }


            var adminId = _currentUserService.UserId;

            userRole.IsActive = false;
            userRole.DeactivatedByUserId = adminId;
            userRole.DeactivatedDate = DateTime.UtcNow;

            userRole.LastModified = DateTime.UtcNow;
            userRole.UserModified = adminId;

            await _userRoleRepository.UpdateAsync(userRole);
            await _userRoleRepository.SaveChangesAsync();
            return true;
        }
    }
}