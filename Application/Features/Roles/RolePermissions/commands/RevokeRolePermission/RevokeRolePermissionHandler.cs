using Application.Common.Models;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.Roles.RolePermissions.commands.RevokeRolePermission
{
    public class RevokeRolePermissionHandler : IRequestHandler<RevokeRolePermissionCommand, Result<bool>>
    {
        private readonly IGenericRepository<RolePermission> _repo;
        private readonly ICurrentUserService _user;

        public RevokeRolePermissionHandler(IRolePermissionRepository repo, ICurrentUserService user)
        { _repo = repo; _user = user; }

        public async Task<Result<bool>> Handle(RevokeRolePermissionCommand request, CancellationToken cancellationToken)
        {
            var Recored = await _repo.GetTrackedAsync(u => u.RoleId == request.RoleId && u.PermissionId == request.PermissionId);

            if (Recored == null)
                return Result<bool>.Failure("لا يمكن سحب الصلاحية من الدور لانها غير موجودة", 404);

            if (!Recored.IsActive)
                return Result<bool>.SuccessWithNote(true, true, "تم سحب الصلاحية من الدور مسبقا.");
                

            Recored.IsActive = false;
            Recored.DeactivatedByUserId = _user.UserId;
            Recored.DeactivatedDate = DateTime.UtcNow;
            Recored.LastModified = DateTime.UtcNow;
            Recored.UserModified = _user.UserId;

            await _repo.UpdateAsync(Recored);
            await _repo.SaveChangesAsync();

            return Result<bool>.Success(true);

        }
    }
}