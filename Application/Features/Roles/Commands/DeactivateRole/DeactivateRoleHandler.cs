using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;

namespace Application.Features.Roles.Commands.DeactivateRole;

public class DeactivateRoleHandler : IRequestHandler<DeactivateRoleCommand, Result<bool>>
{
    private readonly IGenericRepository<Role>  _repository;
    private readonly IGenericRepository<UserRole> _userRoleRepository; 

    private readonly ICurrentUserService _currentUserService;

    public DeactivateRoleHandler(IGenericRepository<Role> repository, IGenericRepository<UserRole> userRoleRepository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _userRoleRepository = userRoleRepository;
        _currentUserService = currentUserService;
    }

    public async Task<Result<bool>> Handle(DeactivateRoleCommand request, CancellationToken cancellationToken)
    {
        var role = await _repository.GetByIdAsync(request.RoleId);
        
        if (role == null)
           return Result<bool>.Failure("لا يمكن تعطيل الدور لانه غير موجود",404);

        if (!role.IsActive)
           return Result<bool>.SuccessWithNote(true, true, "الدور معطل مسبقا");

        //مستقبلا اذا اضفت دور المدير تمنع ان يتم سحب الدور حقه

          if(await _userRoleRepository.AnyAsync(ur => ur.RoleId == request.RoleId && ur.IsActive == true && ur.User.IsActive == true))
               return Result<bool>.Failure("لا يمكن إيقاف هذا الدور لوجود مستخدمين نشطين مرتبطين به. قم بسحب الدور منهم أولاً.");
        

        int adminId = _currentUserService.UserId;
        role.IsActive = false;
        role.DeactivatedByUserId = adminId;
        role.DeactivatedDate = DateTime.UtcNow;
        role.LastModified = DateTime.UtcNow;
        role.UserModified = adminId;

        await _repository.SaveChangesAsync();


        return Result<bool>.Success(true);

    }
}