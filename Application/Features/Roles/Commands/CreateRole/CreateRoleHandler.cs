using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Roles.Commands.CreateRole
{
    public class CreateRoleHandler : IRequestHandler<CreateRoleCommand, int>
    {
        private readonly IRoleRepository _roleRepository;
        private readonly ICurrentUserService _currentUserService; 

        public CreateRoleHandler(IRoleRepository roleRepository, ICurrentUserService currentUserService)
        {
            _roleRepository = roleRepository;
            _currentUserService = currentUserService;
        }

        public async Task<int> Handle(CreateRoleCommand request, CancellationToken cancellationToken)
        {
            var currentUserId = _currentUserService.UserId;

            var role = new Role
            {
                RoleName = request.RoleName.Trim(),
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = currentUserId,
                LastModified = DateTime.UtcNow,
                UserModified = currentUserId
            };

            await _roleRepository.AddAsync(role);
            await _roleRepository.SaveChangesAsync();
            return role.RoleId;
        }
    }
}