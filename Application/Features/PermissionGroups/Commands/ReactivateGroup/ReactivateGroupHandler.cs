using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;


namespace Application.Features.PermissionGroups.Commands.ReactivateGroup
{
    public class ReactivateGroupHandler : IRequestHandler<ReactivateGroupCommand, bool>
    {
        private readonly IPermissionGroupRepository _repo;
        private readonly ICurrentUserService _currentUserService; 

        public ReactivateGroupHandler(IPermissionGroupRepository repo, ICurrentUserService currentUserService)
        {
            _repo = repo;
            _currentUserService = currentUserService;
        }

        public async Task<bool> Handle(ReactivateGroupCommand request, CancellationToken cancellationToken)
        {
            var entity = await _repo.GetByIdAsync(request.GroupId);

            if (entity == null)
                throw new NotFoundException(nameof(PermissionGroup), request.GroupId);

            if (entity.IsActive)
                return true;

            entity.IsActive = true;
            entity.DeactivatedByUserId = null;
            entity.DeactivatedDate = null;

            entity.LastModified = DateTime.UtcNow;
            entity.UserModified = _currentUserService.UserId;

            await _repo.UpdateAsync(entity);
            await _repo.SaveChangesAsync();
            return true;
        }
    }
}