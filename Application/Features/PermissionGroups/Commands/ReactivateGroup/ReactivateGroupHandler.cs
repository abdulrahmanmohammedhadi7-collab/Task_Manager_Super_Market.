using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;


namespace Application.Features.PermissionGroups.Commands.ReactivateGroup
{
    public class ReactivateGroupHandler : IRequestHandler<ReactivateGroupCommand, ActionResponse>
    {
        private readonly IPermissionGroupRepository _repo;
        private readonly ICurrentUserService _currentUserService; 

        public ReactivateGroupHandler(IPermissionGroupRepository repo, ICurrentUserService currentUserService)
        {
            _repo = repo;
            _currentUserService = currentUserService;
        }

        public async Task<ActionResponse> Handle(ReactivateGroupCommand request, CancellationToken cancellationToken)
        {
            var permissionGroup = await _repo.GetByIdAsync(request.GroupId);

            if (permissionGroup == null)
                throw new NotFoundException(nameof(PermissionGroup), request.GroupId);

            if (permissionGroup.IsActive)
            {
                return new ActionResponse
                {
                    Success = true,
                    WasAlreadyInRequestedState = true,
                    Message = "مجموعة الصلاحيات مفعلة مسبقا"
                };
            }

            permissionGroup.IsActive = true;
            permissionGroup.DeactivatedByUserId = null;
            permissionGroup.DeactivatedDate = null;

            permissionGroup.LastModified = DateTime.UtcNow;
            permissionGroup.UserModified = _currentUserService.UserId;

            await _repo.UpdateAsync(permissionGroup);
            await _repo.SaveChangesAsync();

            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = false,
                Message = "تم اعادة تفعيل مجموعة الصلاحيات بنجاح"
            };
        }
    }
}