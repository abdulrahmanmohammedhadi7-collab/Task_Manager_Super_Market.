using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;


namespace Application.Features.Users.Commands.RevokeUserRoles
{
    public class RevokeUserRoleCommandHandler : IRequestHandler<RevokeUserRoleCommand, ActionResponse>
    {
        private readonly IUserRoleRepository _userRoleRepository;
        private readonly ICurrentUserService _currentUserService;

        public RevokeUserRoleCommandHandler(IUserRoleRepository userRoleRepository, ICurrentUserService currentUserService)
        {
            _userRoleRepository = userRoleRepository;
            _currentUserService = currentUserService;
        }

        public async Task<ActionResponse> Handle(RevokeUserRoleCommand request, CancellationToken cancellationToken)
        {
          
            var userRole = await _userRoleRepository.GetUserRoleAsync(request.UserId, request.RoleId);

            
            if (userRole == null)
                throw new NotFoundException(nameof(UserRole), request.RoleId, request.UserId);

            if (!userRole.IsActive)
            {
                return new ActionResponse
                {
                    Success = true,
                    WasAlreadyInRequestedState = true,
                    Message = "تم سحب ربط هذا الدور بالمستخدم مسبقا."
                };
            }


            var adminId = _currentUserService.UserId;

            userRole.IsActive = false;
            userRole.DeactivatedByUserId = adminId;
            userRole.DeactivatedDate = DateTime.UtcNow;

            userRole.LastModified = DateTime.UtcNow;
            userRole.UserModified = adminId;

            await _userRoleRepository.UpdateAsync(userRole);
            await _userRoleRepository.SaveChangesAsync();

            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = false,
                Message = "تم سحب ربط هذا الدور بالمستخدم بنجاح."
            };
        }
    }
}