using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Security;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Commands.CreateUser;

public class CreateUserHandler : IRequestHandler<CreateUserCommand,Result<int>>
{
    private readonly IGenericRepository<User> _repository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ICurrentUserService _currentUserService; 

    public CreateUserHandler(IGenericRepository<User> repository, IPasswordHasher passwordHasher, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _passwordHasher = passwordHasher;
        _currentUserService = currentUserService;
    }

    public async Task<Result<int>> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        var user = new User
        {
            Username = request.Username.Trim(),
            PasswordHash = _passwordHasher.HashPassword(request.Password),
            IsActive = true,
            FailedLoginAttempts = 0,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = _currentUserService.UserId,
            LastModified = DateTime.UtcNow,
            UserModified = _currentUserService.UserId
        };

        await _repository.AddAsync(user);
        await _repository.SaveChangesAsync();

        return Result<int>.Success(user.UserId,201);
    }
}