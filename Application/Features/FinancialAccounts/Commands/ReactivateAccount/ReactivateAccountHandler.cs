using Application.Common.Models;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.FinancialAccounts.Commands.ReactivateAccount
{
    public class ReactivateAccountHandler : IRequestHandler<ReactivateAccountCommand, Result<bool>>
    {
        private readonly IGenericRepository<FinancialAccount> _repository;
        private readonly IGenericRepository<AccountType> _accountTypeRepo;
        private readonly ICurrentUserService _currentUser;
        private readonly IGenericRepository<Currency> _currencyRepository;

        public ReactivateAccountHandler(IGenericRepository<FinancialAccount> repository, IGenericRepository<AccountType> genericRepository, IGenericRepository<Currency> currencyRepository, ICurrentUserService currentUser)
        {
            _repository = repository;
            _currentUser = currentUser;
            _currencyRepository = currencyRepository;
            _accountTypeRepo = genericRepository;
        }
        public async Task<Result<bool>> Handle(ReactivateAccountCommand request, CancellationToken cancellationToken)
        {
            var account = await _repository.GetByIdAsync(request.AccountId);

            if (account == null)
                return Result<bool>.Failure("لا يمكن تفعيل الحساب لانه غير موجود", 404);

            if (account.IsActive == true)
                return Result<bool>.SuccessWithNote(true,true, "الحساب مفعل مسبقاً.");

            // هل العملة الأساسية الخاصة بهذا الحساب ما زالت نشطة؟
            bool isCurrencyActive = await _currencyRepository.AnyAsync(c => c.CurrencyId == account.BaseCurrencyId && c.IsActive);
            if (!isCurrencyActive)
            {
                return Result<bool>.Failure("لا يمكن تفعيل هذا الحساب لأن العملة المرتبطة به (معطلة). قم بتفعيل العملة أولاً، أو أنشئ حساباً جديداً.", 400);
            }

            // هل نوع الحساب ما زال نشط؟
            bool isAccountTypeActive = await _accountTypeRepo.AnyAsync(c => c.AccountTypeId == account.AccountTypeId && c.IsActive);
            if (!isCurrencyActive)
            {
                return Result<bool>.Failure("لا يمكن تفعيل هذا الحساب لأن نوع الحساب المرتبط به (معطل). قم بتفعيل نوع الحساب أولاً",404);
             }
            account.IsActive = true;
            account.DeactivatedByUserId = null;
            account.DeactivatedDate = null;
            account.LastModified = DateTime.UtcNow;
            account.UserModified = _currentUser.UserId;

            await _repository.SaveChangesAsync();

            return Result<bool>.Success(true);
        }
    }
}