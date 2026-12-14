using Application.Common.Models;
using Application.DTOs.Users_Roles;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Roles.Queries.GetAllRoles;

public class GetRolesQueryHandler : IRequestHandler<GetRolesQuery, Result<IReadOnlyList<RoleListItemDto>>>
{
    private readonly IGenericRepository<Role> _roleRepo;

    public GetRolesQueryHandler(IGenericRepository<Role> roleRepo)
    {
        _roleRepo = roleRepo;
    }

    public async Task<Result<IReadOnlyList<RoleListItemDto>>> Handle(GetRolesQuery request, CancellationToken cancellationToken)
    {
        var list = await _roleRepo.GetAllAsync(
            selector: r => new RoleListItemDto(
                r.RoleId,
                r.RoleName,
                r.IsSystem,
                r.IsActive,
                r.UserRoles.Count(ur => ur.IsActive && ur.User.IsActive),
                r.RolePermissions.Count(rp => rp.IsActive && rp.Permission.IsActive)
            ),
            predicate: request.IsActive.HasValue ? r => r.IsActive == request.IsActive.Value : null,
            orderBy: q => q.OrderByDescending(r => r.IsSystem).ThenBy(r => r.RoleName));

        return Result<IReadOnlyList<RoleListItemDto>>.Success(list, 200, "تم جلب قائمة الأدوار الوظيفية بنجاح.");
    }
}