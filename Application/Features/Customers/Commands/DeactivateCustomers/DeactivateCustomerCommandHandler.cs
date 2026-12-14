using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using MediatR;

namespace Application.Features.Customers.Commands.DeactivateCustomers
{
    public class DeactivateCustomerCommandHandler : IRequestHandler<DeactivateCustomerCommand, Result<bool>>
    {
        private readonly ICustomerRepository _CustomerRepo;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;


        public DeactivateCustomerCommandHandler(ICustomerRepository repo, ICurrentUserService user,IDateTimeProvider dateTime)
        { _CustomerRepo = repo; _user = user; _dateTime = dateTime; }

        public async Task<Result<bool>> Handle(DeactivateCustomerCommand request, CancellationToken cancellationToken)
        {
            if(request.CustomerId <= 0)
                return Result<bool>.Failure("معرف العميل غير صالح", 400);

            var customer = await _CustomerRepo.GetByIdAsync(request.CustomerId);

            if (customer == null)
                return Result<bool>.Failure("لا يمكن تعطيل العميل لانه غير موجود", 404);

            if (!customer.IsActive)
                return Result<bool>.SuccessWithNote(true, wasAlreadyInState: true, "العميل معطل مسبقا");

            bool hasOutstandingBalance = await _CustomerRepo.HasAnyOutstandingBalanceAsync(request.CustomerId);
            if (hasOutstandingBalance)
                return Result<bool>.Failure("لا يمكن إيقاف هذا العميل لأن حسابه غير مصفر. يجب تسوية ديونه أو مستحقاته أولاً.");

            DateTime now = _dateTime.Now;

            customer.IsActive = false;
            customer.DeactivatedByUserId = _user.UserId;
            customer.DeactivatedDate = now;

            customer.LastModified = now;
            customer.UserModified = _user.UserId;

            await _CustomerRepo.SaveChangesAsync();

            return Result<bool>.Success(true);
        }
    }
}
