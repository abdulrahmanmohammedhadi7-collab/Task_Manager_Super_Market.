using Application.Common.Models;
using Application.Interfaces;
using MediatR;

namespace Application.Features.Customers.Commands.DeactivateCustomers
{
    public class DeactivateCustomerCommandHandler : IRequestHandler<DeactivateCustomerCommand, Result<bool>>
    {
        private readonly ICustomerRepository _CustomerRepo;
        private readonly ICurrentUserService _user;

        public DeactivateCustomerCommandHandler(ICustomerRepository repo, ICurrentUserService user)
        { _CustomerRepo = repo; _user = user; }

        public async Task<Result<bool>> Handle(DeactivateCustomerCommand request, CancellationToken cancellationToken)
        {
            var customer = await _CustomerRepo.GetByIdAsync(request.CustomerId);

            if (customer == null)
                return Result<bool>.Failure("لا يمكن تعطيل العميل لانه غير موجود");

            if (!customer.IsActive)
                return Result<bool>.SuccessWithNote(true, wasAlreadyInState: true, "العميل معطل مسبقا");

            bool hasOutstandingBalance = await _CustomerRepo.HasAnyOutstandingBalanceAsync(request.CustomerId);
            if (hasOutstandingBalance)
                return Result<bool>.Failure("لا يمكن إيقاف هذا العميل لأن حسابه غير مصفر. يجب تسوية ديونه أو مستحقاته أولاً.");


            customer.IsActive = false;
            customer.DeactivatedByUserId = _user.UserId;
            customer.DeactivatedDate = DateTime.UtcNow;

            customer.LastModified = DateTime.UtcNow;
            customer.UserModified = _user.UserId;

            await _CustomerRepo.SaveChangesAsync();

            return Result<bool>.Success(true);
        }
    }
}
