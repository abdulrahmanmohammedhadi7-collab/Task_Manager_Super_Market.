using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Domain.Entities;
using MediatR;

namespace Application.Features.Roles.Commands.ReactivateRole;

public class ReactivateRoleHandler : IRequestHandler<ReactivateRoleCommand, ActionResponse>
{
    private readonly IGenericRepository<Role> _repository;
    private readonly ICurrentUserService _currentUserService;

    public ReactivateRoleHandler(IGenericRepository<Role> repository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
    }

    public async Task<ActionResponse> Handle(ReactivateRoleCommand request, CancellationToken cancellationToken)
    {
        var role = await _repository.GetByIdAsync(request.RoleId);

        if (role == null)
            throw new NotFoundException(nameof(Role), request.RoleId);

        if (role.IsActive)
        {
            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = true,
                Message = "الدور مفعل مسبقا."
            };

        }


        int adminId = _currentUserService.UserId;
        role.IsActive = true;
        role.DeactivatedByUserId = null;
        role.DeactivatedDate = null;
        role.LastModified = DateTime.UtcNow;
        role.UserModified = adminId;

        await _repository.UpdateAsync(role);
        await _repository.SaveChangesAsync();


        return new ActionResponse
        {
            Success = true,
            WasAlreadyInRequestedState = false,
            Message = "تم اعادة تفعيل الدور بنجاح"
        };

    }
}