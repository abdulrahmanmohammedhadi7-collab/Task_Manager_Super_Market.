using Application.Common.Models;
using Application.Interfaces;
using Domain.Entities;
using MediatR;

namespace Application.Features.FinancialAccounts.Commands.CreateAccount
{
    public class CreateAccountHandler : IRequestHandler<CreateAccountCommand, Result<int>>
    {
        private readonly IGenericRepository<FinancialAccount>  _FinancialAccountrepository;
        private readonly IGenericRepository<AccountType> _accountTypeRepo;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly ICurrentUserService _currentUser;

        public CreateAccountHandler(IGenericRepository<FinancialAccount> financialAccountRepository, IGenericRepository<AccountType> genericRepository, IGenericRepository<Currency> currencyRepository, ICurrentUserService currentUser )
        {
            _FinancialAccountrepository = financialAccountRepository;
            _accountTypeRepo = genericRepository;
            _currencyRepo = currencyRepository;
            _currentUser = currentUser;
        
        
        }

        public async Task<Result<int>> Handle(CreateAccountCommand request, CancellationToken cancellationToken)
        {
            // 1. פحص الـ FKs (وجود הنوع والعملة)
            if (!await _accountTypeRepo.AnyAsync(t => t.AccountTypeId == request.AccountTypeId && t.IsActive))
               return Result<int>.Failure("نوع الحساب غير موجود أو معطل.",404);

            if (!await _currencyRepo.AnyAsync(c => c.CurrencyId == request.BaseCurrencyId && c.IsActive))
                return Result<int>.Failure("العملة المحددة غير موجودة أو معطلة.",404);

            // 2. إنشاء السجل (الرصيد يوضع صفر آلياً)
            int adminId = _currentUser.UserId;
            var account = new FinancialAccount
            {
                AccountName = request.AccountName.Trim(),
                AccountTypeId = request.AccountTypeId,
                BaseCurrencyId = request.BaseCurrencyId,
                CurrentBalance = 0, // 🌟 قيد محاسبي صارم
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };

            await _FinancialAccountrepository.AddAsync(account);
            await _FinancialAccountrepository.SaveChangesAsync();

            return Result<int>.Success(account.AccountId,201);
        }
    }

}
