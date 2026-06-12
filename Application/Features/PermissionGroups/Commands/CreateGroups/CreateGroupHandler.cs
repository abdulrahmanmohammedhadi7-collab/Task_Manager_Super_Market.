using Application.Exceptions;
using Application.Features.PermissionGroups.Commands.CreateGroups;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;


namespace Application.Features.PermissionGroups.Handlers
{
    public class CreateGroupHandler : IRequestHandler<CreateGroupCommand, int>
    {
        private readonly IPermissionGroupRepository _repo;
        private readonly ICurrentUserService _user;
        public CreateGroupHandler(IPermissionGroupRepository repo, ICurrentUserService user) { _repo = repo; _user = user; }

        public async Task<int> Handle(CreateGroupCommand request, CancellationToken cancellationToken)
        {
            var NewPermission_Group = new PermissionGroup
            {
                GroupName = request.GroupName.Trim(),
                DisplayOrder = request.DisplayOrder,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = _user.UserId
            };
            await _repo.AddAsync(NewPermission_Group);
            await _repo.SaveChangesAsync();
            return NewPermission_Group.GroupId;
        }
    }
}