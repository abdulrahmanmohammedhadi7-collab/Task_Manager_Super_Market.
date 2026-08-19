using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Queries.GetAllUser;

public class GetAllUserHandler: IRequestHandler<GetAllUserQuery, IReadOnlyList<UserDto>>
{
    private readonly IGenericRepository<User> _repository;

    public GetAllUserHandler(IGenericRepository<User> repository)
    {
        _repository = repository;
    }

    public async Task<IReadOnlyList<UserDto>> Handle( GetAllUserQuery request,CancellationToken cancellationToken)
    {
        return await _repository.GetAllAsync(u => new UserDto
        {
            UserId = u.UserId,
            Username = u.Username,
            IsActive = u.IsActive
        });

    }
}