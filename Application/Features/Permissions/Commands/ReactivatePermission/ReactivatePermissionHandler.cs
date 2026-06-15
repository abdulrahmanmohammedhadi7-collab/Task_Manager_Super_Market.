using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Permissions.Commands.ReactivatePermission;
  public class ReactivatePermissionHandler : IRequestHandler<ReactivatePermissionCommand, ActionResponse>
{
    private readonly IPermissionRepository _repo;
    private readonly ICurrentUserService _user;
    private readonly IPermissionGroupRepository _groupRepository;

    public ReactivatePermissionHandler(IPermissionRepository repo, IPermissionGroupRepository permissionGroup, ICurrentUserService user)
    { _repo = repo; _user = user; _groupRepository = permissionGroup; }

    public async Task<ActionResponse> Handle(ReactivatePermissionCommand request, CancellationToken cancellationToken)
    {
        var permission = await _repo.GetByIdAsync(request.PermissionId);

        if (permission == null)
            throw new NotFoundException(nameof(Permission), request.PermissionId);

        if (permission.IsActive)
        {
            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = true,
                Message = "الصلاحية مفعلة مسبقاً."
            };

        }

        bool isGroupActive = await _groupRepository.AnyAsync(c => c.GroupId == permission.GroupId && c.IsActive);

        if (!isGroupActive)
        {
            throw new BadRequestException(
                "لا يمكن تفعيل الصلاحية لأن المجموعة غير نشطة أو غير موجودة."
            );
        }

        permission.IsActive = true;
        permission.DeactivatedByUserId = null;
        permission.DeactivatedDate = null;
        permission.LastModified = DateTime.UtcNow;
        permission.UserModified = _user.UserId;

        await _repo.UpdateAsync(permission);
        await _repo.SaveChangesAsync();


        return new ActionResponse
        {
            Success = true,
            WasAlreadyInRequestedState = false,
            Message = "تم اعادة تفعيل الصلاحية بنجاح"
        };
    }
}

