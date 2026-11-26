using Application.Common.Models;
using Application.DTOs.Users_Roles_Permissions;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;

namespace Application.Features.Roles.Queries.GetPermissionTree
{
    public class GetPermissionTreeQueryHandler: IRequestHandler<GetPermissionTreeQuery, Result<IReadOnlyList<PermissionGroupTreeDto>>>
    {
        private readonly IGenericRepository<PermissionGroup> _groupRepo;
        private readonly IGenericRepository<Permission> _permRepo;

        public GetPermissionTreeQueryHandler(IGenericRepository<PermissionGroup> groupRepo,IGenericRepository<Permission> permRepo)
        {
            _groupRepo = groupRepo;
            _permRepo = permRepo;
        }

        public async Task<Result<IReadOnlyList<PermissionGroupTreeDto>>> Handle(GetPermissionTreeQuery request, CancellationToken cancellationToken)
        {
            var groups = await _groupRepo.GetAllAsync(
                selector: g => new { g.GroupId, g.GroupName, g.DisplayOrder },
                predicate: g => g.IsActive,
                orderBy: q => q.OrderBy(g => g.DisplayOrder).ThenBy(g => g.GroupName));

            var permissions = await _permRepo.GetAllAsync(
                selector: p => new { p.GroupId, p.PermissionId, p.PermissionCode, p.Description },
                predicate: p => p.IsActive,
                orderBy: q => q.OrderBy(p => p.PermissionId));

            var permsLookup = permissions.ToLookup(
                p => p.GroupId,
                p => new PermissionItemDto(p.PermissionId, p.PermissionCode, p.Description));

            var tree = groups
                .Select(g => new PermissionGroupTreeDto(
                    g.GroupId,
                    g.GroupName,
                    g.DisplayOrder,
                    permsLookup[g.GroupId].ToList()))
                .Where(g => g.Permissions.Count > 0)
                .ToList();

            return Result<IReadOnlyList<PermissionGroupTreeDto>>.Success(tree, 200, "تم جلب شجرة الصلاحيات بنجاح.");
        }
    }
}
