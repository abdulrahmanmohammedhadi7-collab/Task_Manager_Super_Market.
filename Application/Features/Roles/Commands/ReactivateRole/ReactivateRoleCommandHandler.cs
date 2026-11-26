using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Roles.Commands.ReactivateRole;

public class ReactivateRoleCommandHandler : IRequestHandler<ReactivateRoleCommand, Result<bool>>
{
    private readonly IGenericRepository<Role> _roleRepo;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _dateTime;

    public ReactivateRoleCommandHandler(IGenericRepository<Role> roleRepo,
        ICurrentUserService currentUser,
        IDateTimeProvider dateTime)
    {
        _roleRepo = roleRepo;
        _currentUser = currentUser;
        _dateTime = dateTime;
    }

    public async Task<Result<bool>> Handle(ReactivateRoleCommand request, CancellationToken cancellationToken)
    {
        int adminId = _currentUser.UserId;
        if (adminId <= 0)
            return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

        var role = await _roleRepo.GetByIdAsync(request.RoleId);
        if (role == null)
            return Result<bool>.Failure("الدور الوظيفي المطلوب غير موجود.", 404);

        if (role.IsActive)
            return Result<bool>.Failure("الدور الوظيفي مفعّل بالفعل.", 409);

        role.IsActive = true;
        role.DeactivatedByUserId = null;
        role.DeactivatedDate = null;
        role.LastModified = _dateTime.Now;
        role.UserModified = adminId;

        await _roleRepo.SaveChangesAsync();
        return Result<bool>.Success(true, 200, "تم إعادة تفعيل الدور الوظيفي بنجاح.");
    }
}
