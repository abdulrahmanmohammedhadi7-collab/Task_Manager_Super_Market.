using Application.Common.Models;
using Application.DTOs.Users_Roles;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;

namespace Application.Features.Roles.Queries.GetRoleById;

public class GetRoleByIdQueryHandler : IRequestHandler<GetRoleByIdQuery, Result<RoleDetailsDto>>
{
    private readonly IGenericRepository<Role> _roleRepo;
    private readonly IGenericRepository<RolePermission> _rolePermRepo;

    public GetRoleByIdQueryHandler(IGenericRepository<Role> roleRepo,IGenericRepository<RolePermission> rolePermRepo)
    {
        _roleRepo = roleRepo;
        _rolePermRepo = rolePermRepo;
    }

    public async Task<Result<RoleDetailsDto>> Handle(GetRoleByIdQuery request, CancellationToken cancellationToken)
    {
        if (request.RoleId <= 0)
            return Result<RoleDetailsDto>.Failure("رقم الدور غير صالح.", 400);

        var role = await _roleRepo.GetAsync(
            predicate: r => r.RoleId == request.RoleId,
            selector: r => new { r.RoleId, r.RoleName, r.IsSystem, r.IsActive });

        if (role == null)
            return Result<RoleDetailsDto>.Failure("الدور الوظيفي المطلوب غير موجود.", 404);

        var permIds = await _rolePermRepo.GetAllAsync(
            selector: rp => rp.PermissionId,
            predicate: rp => rp.RoleId == role.RoleId && rp.IsActive && rp.Permission.IsActive);

        return Result<RoleDetailsDto>.Success(
            new RoleDetailsDto(role.RoleId, role.RoleName, role.IsSystem, role.IsActive, permIds),
            200,
            "تم جلب تفاصيل الدور وصلاحياته بنجاح.");
    }
}