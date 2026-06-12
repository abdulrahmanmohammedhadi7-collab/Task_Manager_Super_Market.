using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Permissions.Queries.GetPermissionById
{
    public class GetPermissionByIdHandler
      : IRequestHandler<GetPermissionByIdQuery, PermissionDetalisDto>
    {
        private readonly IPermissionRepository _repo;

        public GetPermissionByIdHandler(IPermissionRepository repo)
        {
            _repo = repo;
        }

        public async Task<PermissionDetalisDto> Handle(
            GetPermissionByIdQuery request,
            CancellationToken cancellationToken)
        {
            var p = await _repo.GetAsync(x => x.PermissionId == request.PermissionId);

            if (p == null)
            {
                throw new NotFoundException( nameof(Permission), request.PermissionId);
            }

            return new PermissionDetalisDto
            {
                PermissionId = p.PermissionId,
                PermissionCode = p.PermissionCode,
                GroupId = p.GroupId,
                Description = p.Description,
                IsActive = p.IsActive,

                CreatedAt = p.CreatedAt,
                CreatedBy = p.CreatedBy,

                LastModified = p.LastModified,
                UserModified = p.UserModified,

                DeactivatedByUserID = p.DeactivatedByUserId,
                DeactivatedDate = p.DeactivatedDate
            };
        }
    }
}
