using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Queries.GetAllUser;

public class GetAllUserHandler
    : IRequestHandler<GetAllUserQuery, IReadOnlyList<UserDto>>
{
    private readonly IGenericRepository<User> _repository;

    // Constructor
    public GetAllUserHandler(IGenericRepository<User> repository)
    {
        _repository = repository;
    }

    public async Task<IReadOnlyList<UserDto>> Handle(
        GetAllUserQuery request,
        CancellationToken cancellationToken)
    {
        var users = await _repository.GetAllAsync();

        return users.Select(u => new UserDto
        {
            UserId = u.UserId,
            Username = u.Username,
            IsActive = u.IsActive
        }).ToList();
    }
}