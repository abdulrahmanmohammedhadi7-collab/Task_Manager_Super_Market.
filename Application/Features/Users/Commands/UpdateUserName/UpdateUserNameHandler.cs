using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Application.Interfaces.Security;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Commands.UpdateUser;
public class UpdateUserNameHandler : IRequestHandler<UpdateUserCommand, bool>
{
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUserService _currentUserService;
    public UpdateUserNameHandler(IUserRepository userRepository, ICurrentUserService currentUserService)
    {
        _userRepository = userRepository;
        _currentUserService = currentUserService;
    }

    public async Task<bool> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdAsync(request.UserIdToUpdate);

        if (user == null)
            throw new NotFoundException(nameof(User), request.UserIdToUpdate);

        if (!user.IsActive)
            throw new BadRequestException("لا يمكن تعديل مستخدم معطّل. قم بتفعيله أولاً.");

        user.Username = request.Username;
        user.LastModified = DateTime.UtcNow;
        user.UserModified = _currentUserService.UserId;

        await _userRepository.UpdateAsync(user);
        await _userRepository.SaveChangesAsync();

        return true;
    }
}