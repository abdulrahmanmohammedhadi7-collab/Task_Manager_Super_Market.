using Application.Common.Models;
using Application.Interfaces;
using Domain.Entities;
using MediatR;

namespace Application.Features.FinancialAccounts.Commands.UpdateAccount
{
    public class UpdateAccountHandler : IRequestHandler<UpdateAccountCommand, Result<bool>>
    {
        private readonly IGenericRepository<FinancialAccount> _FinancialAccountrepository;
        private readonly IGenericRepository<AccountType> _accountTypeRepo;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly ICurrentUserService _currentUser;

        public UpdateAccountHandler(IGenericRepository<FinancialAccount> financialAccountRepository, IGenericRepository<AccountType> genericRepository, IGenericRepository<Currency> currencyRepository, ICurrentUserService currentUser)
        {
            _FinancialAccountrepository = financialAccountRepository;
            _accountTypeRepo = genericRepository;
            _currencyRepo = currencyRepository;
            _currentUser = currentUser;


        }

        public async Task<Result<bool>> Handle(UpdateAccountCommand request, CancellationToken cancellationToken)
        {
            var account = await _FinancialAccountrepository.GetByIdAsync(request.AccountId);

            if (account == null)
                return Result<bool>.Failure("لا يمكن تعديل الحساب لانه غير موجود", 404);

            if (!account.IsActive)
               return Result<bool>.Failure("لا يمكن تعديل الحساب لانه معطل");

            // 🌟 1. القاعدة المحاسبية: منع تغيير الـ FKs אם كان هناك رصيد!
            bool isChangingType = account.AccountTypeId != request.AccountTypeId;
            bool isChangingCurrency = account.BaseCurrencyId != request.BaseCurrencyId;

            if ((isChangingType || isChangingCurrency) && account.CurrentBalance != 0)
            {
                return Result<bool>.Failure("لا يمكن تغيير نوع الحساب أو عملته لأن رصيده لا يساوي صفراً. قم بتصفية الرصيد أولاً.", 400);
            }

            // لا نرهق הדاتابيز אلا إذا أرسل المستخدم قيمة جديدة!
   
            if (isChangingType)
            {
                if (!await _accountTypeRepo.AnyAsync(t => t.AccountTypeId == request.AccountTypeId && t.IsActive))
                    return Result<bool>.Failure("لا يمكن التعديل على الحساب لان نوع الحساب الجديد غير موجود أو معطل.", 400);
            }

            if (isChangingCurrency)
            {
                if (!await _currencyRepo.AnyAsync(c => c.CurrencyId == request.BaseCurrencyId && c.IsActive))
                    return Result<bool>.Failure(" لا يمكن التعديل على الحساب لان العملة الجديدة غير موجودة أو معطلة.", 400);
            }

            // 3. التحديث
            account.AccountName = request.AccountName.Trim();
            account.AccountTypeId = request.AccountTypeId;
            account.BaseCurrencyId = request.BaseCurrencyId;
            account.LastModified = DateTime.UtcNow;
            account.UserModified = _currentUser.UserId;

            await _FinancialAccountrepository.SaveChangesAsync();

            return Result<bool>.Success(true);
        }
    }
}
