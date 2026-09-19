using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Queries.GetUserDetailes;

public class GetUserByIdHandler : IRequestHandler<GetUserByIdQuery, Result<UserDetalisDto>>
{
    private readonly IGenericRepository<User> _repository;

    public GetUserByIdHandler(IGenericRepository<User> repository)
    {
        _repository = repository;
    }

    public async Task<Result<UserDetalisDto>> Handle(GetUserByIdQuery request, CancellationToken cancellationToken)
    { 

        var userDetails = await _repository.GetAsync(
            predicate: u => u.UserId == request.Id, 
            selector: u => new UserDetalisDto  
            {
                UserId = u.UserId,
                Username = u.Username,
                IsActive = u.IsActive,
                LastLoginDate = u.LastLoginDate,
                CreatedAt = u.CreatedAt,
                LastModified = u.LastModified,
                DeactivatedDate = u.DeactivatedDate,


                  Roles = u.UserRoles
                         .Where(ur => ur.IsActive == true && ur.Role.IsActive == true)
                         .Select(ur => new UserRoleSummaryDto
                         {
                             RoleId = ur.RoleId,
                             RoleName = ur.Role.RoleName
                         }).ToArray()
            });

        if (userDetails == null)
            return Result<UserDetalisDto>.Failure("المستخدم غير موجود.", 404);

        return Result<UserDetalisDto>.Success(userDetails);
    }
}