using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Commands.ReactivateUser;
public class ReactivateUserCommandHandler : IRequestHandler<ReactivateUserCommand, Result<bool>>
{
    private readonly IGenericRepository<User> _userRepository;
    private readonly ICurrentUserService _currentUserService;

    public ReactivateUserCommandHandler(IGenericRepository<User> userRepository, ICurrentUserService currentUserService)
    {
        _userRepository = userRepository;
        _currentUserService = currentUserService;

    }
    public async Task<Result<bool>> Handle(ReactivateUserCommand request, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdAsync(request.UserIdToReactivate);

        if (user == null)
            return Result<bool>.Failure("لا يمكن تفعيل المستخدم لانه غير موجود", 404);

        if (user.IsActive)
            return Result<bool>.SuccessWithNote(true, true, "المستخدم مفعل مسبقا");

        user.IsActive = true;
        user.DeactivatedByUserId = null; 
        user.DeactivatedDate = null;

        user.FailedLoginAttempts = 0;

        user.LastModified = DateTime.UtcNow;
        user.UserModified = _currentUserService.UserId;

        await _userRepository.SaveChangesAsync();

        return Result<bool>.Success(true);
    }
}