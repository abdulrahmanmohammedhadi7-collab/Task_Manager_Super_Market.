using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace Application.Features.Roles.Commands.DeactivateRole;

public class DeactivateRoleHandler : IRequestHandler<DeactivateRoleCommand, ActionResponse>
{
    private readonly IGenericRepository<Role> _repository;
    private readonly IUserRoleRepository _userRoleRepository; 

    private readonly ICurrentUserService _currentUserService;

    public DeactivateRoleHandler(IGenericRepository<Role> repository, IUserRoleRepository userRoleRepository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _userRoleRepository = userRoleRepository;
        _currentUserService = currentUserService;
    }

    public async Task<ActionResponse> Handle(DeactivateRoleCommand request, CancellationToken cancellationToken)
    {
        var role = await _repository.GetByIdAsync(request.RoleId);
        
        if (role == null)
            throw new NotFoundException(nameof(Role), request.RoleId);

        if (!role.IsActive)
        {
            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = true,
                Message = "تم تعطيل الدور مسبقا."
            };

        }

        //مستقبلا اذا اضفت دور المدير تمنع ان يتم سحب الدور حقه
        bool hasUsers = await _userRoleRepository.HasActiveUsersInRoleAsync(request.RoleId);
        if (hasUsers)
        {
            throw new BadRequestException(
                "لا يمكن إيقاف هذا الدور لوجود مستخدمين نشطين مرتبطين به. قم بسحب الدور منهم أولاً."
            );
        }

        int adminId = _currentUserService.UserId;
        role.IsActive = false;
        role.DeactivatedByUserId = adminId;
        role.DeactivatedDate = DateTime.UtcNow;
        role.LastModified = DateTime.UtcNow;
        role.UserModified = adminId;

        await _repository.UpdateAsync(role);
        await _repository.SaveChangesAsync();


        return new ActionResponse
        {
            Success = true,
            WasAlreadyInRequestedState = false,
            Message = "تم تعطيل الدور بنجاح."
        };

    }
}