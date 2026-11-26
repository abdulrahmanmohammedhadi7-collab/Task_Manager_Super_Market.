using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.FinancialAccounts.Commands.CreateAccount
{
    public class CreateFinancialAccountCommandHandler : IRequestHandler<CreateFinancialAccountCommand, Result<int>>
    {
        private readonly IFinancialAccountRepository _accountRepo;
        private readonly IGenericRepository<AccountType> _typeRepo;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public CreateFinancialAccountCommandHandler(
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

        public async Task<Result<int>> Handle(CreateFinancialAccountCommand request, CancellationToken cancellationToken)
        {
            int adminId = _user.UserId;
            if (adminId <= 0)
                return Result<int>.Failure("بيانات المستخدم غير صالحة.", 401);

            if (!await _typeRepo.AnyAsync(t => t.AccountTypeId == request.AccountTypeId && t.IsActive))
                return Result<int>.Failure("نوع الحساب المالي غير موجود أو معطّل.", 400);

            if (!await _currencyRepo.AnyAsync(c => c.CurrencyId == request.BaseCurrencyId && c.IsActive))
                return Result<int>.Failure("العملة المحددة غير موجودة أو معطّلة.", 400);

            DateTime now = _dateTime.Now;
            var account = new FinancialAccount
            {
                AccountName = request.AccountName.Trim(),
                AccountTypeId = request.AccountTypeId,
                BaseCurrencyId = request.BaseCurrencyId,
                IsSystem = false,
                IsActive = true,
                CreatedAt = now,
                CreatedBy = adminId,
                LastModified = now,
                UserModified = adminId
            };

            await _accountRepo.AddAsync(account);
            await _accountRepo.SaveChangesAsync();

            return Result<int>.Success(account.AccountId, 201, "تم إنشاء الحساب المالي بنجاح.");
        }
    }
}


