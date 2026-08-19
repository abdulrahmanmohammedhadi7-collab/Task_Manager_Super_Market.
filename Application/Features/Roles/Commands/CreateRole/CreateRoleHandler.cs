using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;


namespace Application.Features.Roles.Commands.CreateRole
{
    public class CreateRoleHandler : IRequestHandler<CreateRoleCommand, Result<int>>
    {
        private readonly IGenericRepository<Role> _roleRepository;
        private readonly ICurrentUserService _currentUserService; 

        public CreateRoleHandler(IGenericRepository<Role> roleRepository, ICurrentUserService currentUserService)
        {
            _roleRepository = roleRepository;
            _currentUserService = currentUserService;
        }

        public async Task<Result<int>> Handle(CreateRoleCommand request, CancellationToken cancellationToken)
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
            return Result<int>.Success(role.RoleId,201);
        }
    }
}