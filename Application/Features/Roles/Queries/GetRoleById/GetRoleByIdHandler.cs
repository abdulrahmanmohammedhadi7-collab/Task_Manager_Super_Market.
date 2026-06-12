using Application.DTOs;
using Application.Exceptions; 
using Application.Interfaces;
using Domain.Entities;
using MediatR;

namespace Application.Features.Roles.Queries.GetRoleById;

public class GetRoleByIdHandler : IRequestHandler<GetRoleByIdQuery, RoleDetalisDto>
{
    private readonly IGenericRepository<Role> _repository;

    public GetRoleByIdHandler(IGenericRepository<Role> repository)
    {
        _repository = repository;
    }

    public async Task<RoleDetalisDto> Handle(GetRoleByIdQuery request, CancellationToken cancellationToken)
    {

        var role = await _repository.GetAsync(r => r.RoleId == request.RoleId);

        if (role == null)
        {
            throw new NotFoundException(nameof(Role), request.RoleId);
        }

        return new RoleDetalisDto
        {
            RoleId = role.RoleId,
            RoleName = role.RoleName,
            IsActive = role.IsActive,
            CreatedAt = role.CreatedAt,
            CreatedBy = role.CreatedBy,
            LastModified = role.LastModified,
            UserModified = role.UserModified,
            DeactivatedByUserId = role.DeactivatedByUserId,
            DeactivatedDate = role.DeactivatedDate
        };
    }
}