using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using FluentValidation;
using MediatR;

namespace Application.Features.Users.Commands.ReactivateUser;
public class ReactivateUserCommandHandler : IRequestHandler<ReactivateUserCommand, bool>
{
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUserService _currentUserService;

    public ReactivateUserCommandHandler(IUserRepository userRepository, ICurrentUserService currentUserService)
    {
        _userRepository = userRepository;
        _currentUserService = currentUserService;

    }
    public async Task<bool> Handle(ReactivateUserCommand request, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdAsync(request.UserIdToReactivate);

        if (user == null)
            throw new NotFoundException(nameof(User), request.UserIdToReactivate);

        if (user.IsActive)
        {
            throw new BadRequestException("المستخدم مفعّل بالفعل.");
        }

        user.IsActive = true;
        user.DeactivatedByUserId = null; 
        user.DeactivatedDate = null;

        user.FailedLoginAttempts = 0;

        user.LastModified = DateTime.UtcNow;
        user.UserModified = _currentUserService.UserId;

        await _userRepository.UpdateAsync(user);
        await _userRepository.SaveChangesAsync();

        return true;
    }
}