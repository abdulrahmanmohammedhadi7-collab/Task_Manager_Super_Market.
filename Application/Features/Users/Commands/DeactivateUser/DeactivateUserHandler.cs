using Application.Common.Models;
using Application.Interfaces;
using Domain.Entities;
using MediatR;

namespace Application.Features.Users.Commands.DeactivateUser;

public class DeactivateUserHandler : IRequestHandler<DeactivateUserCommand, Result<bool>>
{
    private readonly IGenericRepository<User> _repository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IGenericRepository<Period> _periodRepository;

    public DeactivateUserHandler(IGenericRepository<User> repository, IGenericRepository<Period> periodRepository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
        _periodRepository = periodRepository;
    }

    public async Task<Result<bool>> Handle(DeactivateUserCommand request, CancellationToken cancellationToken)
    {
        var userToDeactivate = await _repository.GetByIdAsync(request.UserIdToDeactivate);

        if (userToDeactivate == null)
            return Result<bool>.Failure("لا يمكن نعطيل المستخدم لانه غير موجود", 404);

        if (!userToDeactivate.IsActive)
            return Result<bool>.SuccessWithNote(true, true, "المستخدم معطل مسبقا");


        if (userToDeactivate.UserId == _currentUserService.UserId)
            return Result<bool>.Failure("لا يمكنك إيقاف حسابك الخاص.");

        if (userToDeactivate.UserId == 1)
            return Result<bool>.Failure("لا يمكن إيقاف مستخدم النظام (SYSTEM).");

        var hasOpenPeriod = await _periodRepository.AnyAsync(p => p.OpenedByUserId == userToDeactivate.UserId && p.IsClosed == false && p.IsActive == true);

        if (hasOpenPeriod)
            return Result<bool>.Failure("لا يمكن إيقاف هذا المستخدم لأن لديه فترة/صندوق مبيعات مفتوح. يرجى إغلاق الصندوق أولاً.",409);


        userToDeactivate.IsActive = false;

        userToDeactivate.DeactivatedByUserId = _currentUserService.UserId;
        userToDeactivate.DeactivatedDate = DateTime.UtcNow;

        userToDeactivate.LastModified = DateTime.UtcNow;
        userToDeactivate.UserModified = _currentUserService.UserId;

        await _repository.SaveChangesAsync();

        return Result<bool>.Success(true);
    }
}