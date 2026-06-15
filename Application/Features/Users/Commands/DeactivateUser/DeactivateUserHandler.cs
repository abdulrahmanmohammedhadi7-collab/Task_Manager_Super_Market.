using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace Application.Features.Users.Commands.DeactivateUser;

public class DeactivateUserHandler : IRequestHandler<DeactivateUserCommand, ActionResponse>
{
    private readonly IGenericRepository<User> _repository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IPeriodRepository _periodRepository;

    public DeactivateUserHandler(IGenericRepository<User> repository, IPeriodRepository periodRepository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
        _periodRepository = periodRepository;
    }

    public async Task<ActionResponse> Handle(DeactivateUserCommand request, CancellationToken cancellationToken)
    {
        var userToDeactivate = await _repository.GetByIdAsync(request.UserIdToDeactivate);

        if (userToDeactivate == null)
            throw new NotFoundException(nameof(User), request.UserIdToDeactivate);

        if (!userToDeactivate.IsActive)
        {
            return new ActionResponse
            {
                Success = true, 
                WasAlreadyInRequestedState = true,
                Message = "المستخدم معطل مسبقاً." 
            };
        }


        if (userToDeactivate.UserId == _currentUserService.UserId)
            throw new BadRequestException("لا يمكنك إيقاف حسابك الخاص.");

        if (userToDeactivate.UserId == 1)
                throw new BadRequestException("لا يمكن إيقاف مستخدم النظام (SYSTEM).");

        bool hasOpenPeriod = await _periodRepository.HasOpenPeriodForUserAsync(userToDeactivate.UserId);
            if (hasOpenPeriod)
                throw new BadRequestException("لا يمكن إيقاف هذا المستخدم لأن لديه فترة/صندوق مبيعات مفتوح. يرجى إغلاق الصندوق أولاً.");


        userToDeactivate.IsActive = false;

        userToDeactivate.DeactivatedByUserId = _currentUserService.UserId;
        userToDeactivate.DeactivatedDate = DateTime.UtcNow;

        userToDeactivate.LastModified = DateTime.UtcNow;
        userToDeactivate.UserModified = _currentUserService.UserId;

        await _repository.UpdateAsync(userToDeactivate);
        await _repository.SaveChangesAsync();

        return new ActionResponse
        {
            Success = true,
            WasAlreadyInRequestedState = false,
            Message = "تم إيقاف المستخدم بنجاح." 
        };
    }
}