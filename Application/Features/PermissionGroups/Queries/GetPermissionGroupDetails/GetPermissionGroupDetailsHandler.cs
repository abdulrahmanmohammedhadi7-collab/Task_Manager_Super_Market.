using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;

namespace Application.Features.PermissionGroups.Queries.GetDetails
{
    public class GetPermissionGroupDetailsHandler
        : IRequestHandler<GetPermissionGroupDetailsQuery, PermissionGroupDetalisDto>
    {
        private readonly IGenericRepository<PermissionGroup> _repository;

        public GetPermissionGroupDetailsHandler(IGenericRepository<PermissionGroup> repository)
        {
            _repository = repository;
        }

        public async Task<PermissionGroupDetalisDto> Handle(GetPermissionGroupDetailsQuery request, CancellationToken cancellationToken)
        {
            var group = await _repository.GetAsync(g => g.GroupId == request.GroupId);

            if (group == null)
                throw new NotFoundException(nameof(PermissionGroup), request.GroupId);

            return new PermissionGroupDetalisDto
            {
                GroupId = group.GroupId,
                GroupName = group.GroupName,
                DisplayOrder = group.DisplayOrder,
                IsActive = group.IsActive,
                CreatedAt = group.CreatedAt,
                CreatedBy = group.CreatedBy,
                LastModified = group.LastModified,
                UserModified = group.UserModified,
                DeactivatedByUserID = group.DeactivatedByUserId,
                DeactivatedDate = group.DeactivatedDate
            };
        }
    }
}