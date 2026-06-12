using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Roles.Commands.UpdateRole
{
    public class UpdateRoleHandler : IRequestHandler<UpdateRoleCommand, bool>
    {
        private readonly IRoleRepository _roleRepository;
        private readonly ICurrentUserService _currentUserService; 

        public UpdateRoleHandler(IRoleRepository roleRepository, ICurrentUserService currentUserService)
        {
            _roleRepository = roleRepository;
            _currentUserService = currentUserService;
        }

        public async Task<bool> Handle(UpdateRoleCommand request, CancellationToken cancellationToken)
        {
            var role = await _roleRepository.GetByIdAsync(request.RoleId);

            if (role == null)
                throw new NotFoundException(nameof(Role), request.RoleId);

            if (!role.IsActive)
            {
                throw new ValidationException(new[]
                {
            new ValidationFailure(
                "RoleId",
                "لا يمكن تعديل دور معطل. قم بتفعيله أولاً.")
        });
            }

            role.RoleName = request.RoleName.Trim();

            role.LastModified = DateTime.UtcNow;
            role.UserModified = _currentUserService.UserId; 

            await _roleRepository.UpdateAsync(role);
            await _roleRepository.SaveChangesAsync();
            return true;
        }
    }
}