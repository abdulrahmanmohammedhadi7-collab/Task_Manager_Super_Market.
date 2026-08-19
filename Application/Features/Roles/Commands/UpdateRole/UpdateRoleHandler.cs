using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;


namespace Application.Features.Roles.Commands.UpdateRole
{
    public class UpdateRoleHandler : IRequestHandler<UpdateRoleCommand,Result<bool>>
    {
        private readonly IGenericRepository<Role> _roleRepository;
        private readonly ICurrentUserService _currentUserService; 

        public UpdateRoleHandler(IGenericRepository<Role> roleRepository, ICurrentUserService currentUserService)
        {
            _roleRepository = roleRepository;
            _currentUserService = currentUserService;
        }

        public async Task<Result<bool>> Handle(UpdateRoleCommand request, CancellationToken cancellationToken)
        {
            var role = await _roleRepository.GetByIdAsync(request.RoleId);

            if (role == null)
                return Result<bool>.Failure("لا يمكن تعديل الدور لانه غير موجود", 404);

            if (!role.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل الدور لانه معطل");

            role.RoleName = request.RoleName.Trim();
            role.LastModified = DateTime.UtcNow;
            role.UserModified = _currentUserService.UserId; 

            await _roleRepository.SaveChangesAsync();

            return Result<bool>.Success(true);
        }
    }
}