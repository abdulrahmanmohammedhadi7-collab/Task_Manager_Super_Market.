using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Commands.UpdateUser;
public class UpdateUserNameHandler : IRequestHandler<UpdateUserCommand,Result<bool>>
{
    private readonly IGenericRepository<User> _userRepository;
    private readonly ICurrentUserService _currentUserService;
    public UpdateUserNameHandler(IGenericRepository<User> userRepository, ICurrentUserService currentUserService)
    {
        _userRepository = userRepository;
        _currentUserService = currentUserService;
    }

    public async Task<Result<bool>> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdAsync(request.UserIdToUpdate);

        if (user == null)
            return Result<bool>.Failure("لا يمكن تعديل المستخدم لانه غير موجود", 404);

        if (!user.IsActive)
            return Result<bool>.Failure("لا يمكن تعديل مستخدم معطل.");

        user.Username = request.Username.Trim();
        user.LastModified = DateTime.UtcNow;
        user.UserModified = _currentUserService.UserId;

        await _userRepository.SaveChangesAsync();

        return Result<bool>.Success(true);
    }
}