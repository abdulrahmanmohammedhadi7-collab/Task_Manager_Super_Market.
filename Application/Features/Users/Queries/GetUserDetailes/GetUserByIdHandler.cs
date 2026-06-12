using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Queries.GetUserDetailes;

public class GetUserByIdHandler : IRequestHandler<GetUserByIdQuery, UserDetalisDto>
{
    private readonly IGenericRepository<User> _repository;

    public GetUserByIdHandler(IGenericRepository<User> repository)
    {
        _repository = repository;
    }

    public async Task<UserDetalisDto> Handle(GetUserByIdQuery request, CancellationToken cancellationToken)
    {
        var user = await _repository.GetAsync(u => u.UserId == request.Id);

     
        if (user == null)
        {
            throw new NotFoundException(nameof(User), request.Id);
        }

        return new UserDetalisDto
        {
            UserId = user.UserId,
            Username = user.Username,
            IsActive = user.IsActive,
            LastLoginDate = user.LastLoginDate,
            CreatedAt = user.CreatedAt,
            CreatedBy = user.CreatedBy,
            LastModified = user.LastModified,
            UserModified = user.UserModified,
            DeactivatedByUserId = user.DeactivatedByUserId,
            DeactivatedDate = user.DeactivatedDate
        };
    }
}