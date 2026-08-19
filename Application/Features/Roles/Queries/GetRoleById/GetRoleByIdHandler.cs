using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;

namespace Application.Features.Roles.Queries.GetRoleById;

public class GetRoleByIdHandler : IRequestHandler<GetRoleByIdQuery,Result<RoleDetalisDto>>
{
    private readonly IGenericRepository<Role> _repository;

    public GetRoleByIdHandler(IGenericRepository<Role> repository)
    {
        _repository = repository;
    }

    public async Task<Result<RoleDetalisDto>> Handle(GetRoleByIdQuery request, CancellationToken cancellationToken)
    {

        var role = await _repository.GetAsync( 
            
           predicate: u => u.RoleId == request.RoleId,
           selector : r => new RoleDetalisDto
           {
               RoleId = r.RoleId,
               RoleName = r.RoleName,
               IsActive = r.IsActive,
               CreatedAt = r.CreatedAt,
               CreatedBy = r.CreatedBy,
               LastModified = r.LastModified,
               UserModified = r.UserModified,
               DeactivatedByUserId = r.DeactivatedByUserId,
               DeactivatedDate = r.DeactivatedDate,


               Users = r.UserRoles
                             .Where(ur => ur.IsActive == true && ur.User.IsActive == true)
                             .Select(ur => new UserInRoleDto
                             {
                                 UserId = ur.UserId,
                                 Username = ur.User.Username,
                                 AssignedAt = ur.CreatedAt
                             }).ToList()

           });

        if (role == null)
            return Result<RoleDetalisDto>.Failure("لا يمكن جلب تفاصيل الدور لانه غير موجود", 404);

        return Result<RoleDetalisDto>.Success(role);
    }
}