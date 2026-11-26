using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.FinancialAccounts.Commands.ReactivateAccount
{

    public class ReactivateFinancialAccountCommandHandler : IRequestHandler<ReactivateFinancialAccountCommand, Result<bool>>
    {
        private readonly IFinancialAccountRepository _accountRepo;
        private readonly IGenericRepository<AccountType> _typeRepo;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public ReactivateFinancialAccountCommandHandler(
            IFinancialAccountRepository accountRepo,
            IGenericRepository<AccountType> typeRepo,
            IGenericRepository<Currency> currencyRepo,
            IDateTimeProvider dateTime,
            ICurrentUserService user)
        {
            _accountRepo = accountRepo;
            _typeRepo = typeRepo;
            _currencyRepo = currencyRepo;
            _dateTime = dateTime;
            _user = user;
        }

        public async Task<Result<bool>> Handle(ReactivateFinancialAccountCommand request, CancellationToken cancellationToken)
        {
            int adminId = _user.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var account = await _accountRepo.GetByIdAsync(request.AccountId);
            if (account == null)
                return Result<bool>.Failure("الحساب المالي المطلوب غير موجود.", 404);

            if (account.IsActive)
                return Result<bool>.Failure("الحساب المالي مفعّل بالفعل.", 409);

            if (!await _typeRepo.AnyAsync(t => t.AccountTypeId == account.AccountTypeId && t.IsActive))
                return Result<bool>.Failure("لا يمكن تفعيل الحساب لأن نوع الحساب المرتبط به معطّل.", 400);

            if (!await _currencyRepo.AnyAsync(c => c.CurrencyId == account.BaseCurrencyId && c.IsActive))
                return Result<bool>.Failure("لا يمكن تفعيل الحساب لأن العملة المرتبطة به معطّلة.", 400);

            account.IsActive = true;
            account.DeactivatedByUserId = null;
            account.DeactivatedDate = null;
            account.LastModified = _dateTime.Now;
            account.UserModified = adminId;

            await _accountRepo.SaveChangesAsync();
            return Result<bool>.Success(true, 200, "تم إعادة تفعيل الحساب المالي بنجاح.");
        }
    }
}