using Application.Exceptions;
using Application.Features.PermissionGroups.Commands.UpdateGroup;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using System.Security;


namespace Application.Features.PermissionGroups.Handlers
{
    public class UpdateGroupHandler : IRequestHandler<UpdateGroupCommand, bool>
    {
        private readonly IPermissionGroupRepository _repo;
        private readonly ICurrentUserService _user;
        public UpdateGroupHandler(IPermissionGroupRepository repo, ICurrentUserService user) { _repo = repo; _user = user; }

        public async Task<bool> Handle(UpdateGroupCommand request, CancellationToken cancellationToken)
        {
            var Permission_Group = await _repo.GetByIdAsync(request.GroupId);

            if (Permission_Group == null)
                throw new NotFoundException(nameof(PermissionGroup), request.GroupId);

            if (!Permission_Group.IsActive)
            {
                throw new BadRequestException(
                    "لا يمكن تعديل مجموعة الصلاحية لأنها غير نشطة. قم بتفعيلها أولاً."
                );
            }

            Permission_Group.GroupName = request.GroupName.Trim();
            Permission_Group.DisplayOrder = request.DisplayOrder;
            Permission_Group.LastModified = DateTime.UtcNow;
            Permission_Group.UserModified = _user.UserId;

            await _repo.UpdateAsync(Permission_Group);
            await _repo.SaveChangesAsync();
            return true;
        }
    }
}
