using Application.Common.Models;
using Application.Interfaces;
using Domain.Entities;
using MediatR;

namespace Application.Features.Roles.Commands.ReactivateRole;

public class ReactivateRoleHandler : IRequestHandler<ReactivateRoleCommand, Result<bool>>
{
    private readonly IGenericRepository<Role> _repository;
    private readonly ICurrentUserService _currentUserService;

    public ReactivateRoleHandler(IGenericRepository<Role> repository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
    }

    public async Task<Result<bool>> Handle(ReactivateRoleCommand request, CancellationToken cancellationToken)
    {
        var role = await _repository.GetByIdAsync(request.RoleId);

        if (role == null)
            return Result<bool>.Failure("لا يمكن تفعيل دور غير موجود", 404);

        if (role.IsActive)
            return Result<bool>.SuccessWithNote(true, true, "الدور مفعل مسبقا");


        int adminId = _currentUserService.UserId;
        role.IsActive = true;
        role.DeactivatedByUserId = null;
        role.DeactivatedDate = null;
        role.LastModified = DateTime.UtcNow;
        role.UserModified = adminId;

        await _repository.SaveChangesAsync();


        return Result<bool>.Success(true);

    }
}