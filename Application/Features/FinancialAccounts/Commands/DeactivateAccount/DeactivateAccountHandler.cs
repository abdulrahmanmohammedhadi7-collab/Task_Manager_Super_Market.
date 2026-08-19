using Application.Common.Models;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.FinancialAccounts.Commands.DeactivateAccount
{
    public class DeactivateAccountHandler : IRequestHandler<DeactivateAccountCommand, Result<bool>>
    {
        private readonly IGenericRepository<FinancialAccount> _repository;
        private readonly ICurrentUserService _currentUser;

        public DeactivateAccountHandler(IGenericRepository<FinancialAccount> repository, ICurrentUserService currentUser)
        {
            _repository = repository;
            _currentUser = currentUser;
        }

        public async Task<Result<bool>> Handle(DeactivateAccountCommand request, CancellationToken cancellationToken)
        {
            var account = await _repository.GetByIdAsync(request.AccountId);

            if (account == null)
                return Result<bool>.Failure("لا يمكن تعطيل الحساب لانه غير موجود", 404);

            if (!account.IsActive)
                return Result<bool>.SuccessWithNote(true,true,"الحساب معطل مسبقاً.");

            // 🚨 القاعدة المحاسبية الصارمة: يمنع تعطيل حساب فيه أموال (بالموجب أو بالسالب)
            if (account.CurrentBalance != 0)
             return Result<bool>.Failure($"لا يمكن إيقاف الحساب. يجب تصفية الرصيد أولاً (الرصيد الحالي: {account.CurrentBalance}).");

            int adminId = _currentUser.UserId;
            account.IsActive = false;
            account.DeactivatedByUserId = adminId;
            account.DeactivatedDate = DateTime.UtcNow;
            account.LastModified = DateTime.UtcNow;
            account.UserModified = adminId;

            await _repository.SaveChangesAsync();

            return Result<bool>.Success(true);
        }
    }
}
