using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.Roles.Queries.GetAllRoles;

public class GetRolesHandler : IRequestHandler<GetRolesQuery, IReadOnlyList<RoleDto>>
{
    private readonly IGenericRepository<Role> _repository;

    public GetRolesHandler(IGenericRepository<Role> repository)
    {
        _repository = repository;
    }

    public async Task<IReadOnlyList<RoleDto>> Handle(GetRolesQuery request, CancellationToken cancellationToken)
    {
        var roles = await _repository.GetAllAsync();

        var roleDtos = roles
            .Select(r => new RoleDto
            {
                RoleId = r.RoleId,
                RoleName = r.RoleName,
                IsActive = r.IsActive
            })
            .ToList();

        return roleDtos;
    }
}