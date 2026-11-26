using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.FinancialAccounts.Commands.UpdateAccount
{

    public class UpdateFinancialAccountCommandHandler : IRequestHandler<UpdateFinancialAccountCommand, Result<bool>>
    {
        private readonly IFinancialAccountRepository _accountRepo;
        private readonly IGenericRepository<AccountType> _typeRepo;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly IGenericRepository<CashTransaction> _cashRepo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public UpdateFinancialAccountCommandHandler(
            IFinancialAccountRepository accountRepo,
            IGenericRepository<AccountType> typeRepo,
            IGenericRepository<Currency> currencyRepo,
            IGenericRepository<CashTransaction> cashRepo,
            IDateTimeProvider dateTime,
            ICurrentUserService user)
        {
            _accountRepo = accountRepo;
            _typeRepo = typeRepo;
            _currencyRepo = currencyRepo;
            _cashRepo = cashRepo;
            _dateTime = dateTime;
            _user = user;
        }

        public async Task<Result<bool>> Handle(UpdateFinancialAccountCommand request, CancellationToken cancellationToken)
        {
            int adminId = _user.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var account = await _accountRepo.GetByIdAsync(request.AccountId);
            if (account == null)
                return Result<bool>.Failure("الحساب المالي المطلوب غير موجود.", 404);

            if (!account.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل حساب مالي معطّل. يرجى تفعيله أولاً.", 400);

            bool typeOrCurrencyChanged = account.AccountTypeId != request.AccountTypeId || account.BaseCurrencyId != request.BaseCurrencyId;
            if (typeOrCurrencyChanged)
            {
                if (account.IsSystem)
                    return Result<bool>.Failure("لا يمكن تغيير نوع أو عملة حساب مالي أساسي في النظام.", 400);

                bool hasTransactions = await _cashRepo.AnyAsync(ct => ct.AccountId == account.AccountId);
                if (hasTransactions)
                    return Result<bool>.Failure(
                        "لا يمكن تغيير نوع أو عملة الحساب المالي لوجود حركات مالية تاريخية مسجلة عليه.", 409);

                if (!await _typeRepo.AnyAsync(t => t.AccountTypeId == request.AccountTypeId && t.IsActive))
                    return Result<bool>.Failure("نوع الحساب المالي غير موجود أو معطّل.", 400);

                if (!await _currencyRepo.AnyAsync(c => c.CurrencyId == request.BaseCurrencyId && c.IsActive))
                    return Result<bool>.Failure("العملة المحددة غير موجودة أو معطّلة.", 400);
            }

            account.AccountName = request.AccountName.Trim();
            account.AccountTypeId = request.AccountTypeId;
            account.BaseCurrencyId = request.BaseCurrencyId;
            account.LastModified = _dateTime.Now;
            account.UserModified = adminId;

            await _accountRepo.SaveChangesAsync();

            return Result<bool>.Success(true, 200, "تم تعديل بيانات الحساب المالي بنجاح.");
        }
    }
}

