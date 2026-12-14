using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using MediatR;


namespace Application.Features.FinancialAccounts.Commands.DeactivateAccount
{
    public class DeactivateFinancialAccountCommandHandler : IRequestHandler<DeactivateFinancialAccountCommand, Result<bool>>
    {
        private readonly IFinancialAccountRepository _accountRepo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public DeactivateFinancialAccountCommandHandler(
            IFinancialAccountRepository accountRepo,
            IDateTimeProvider dateTime,
            ICurrentUserService user)
        {
            _accountRepo = accountRepo;
            _dateTime = dateTime;
            _user = user;
        }

        public async Task<Result<bool>> Handle(DeactivateFinancialAccountCommand request, CancellationToken cancellationToken)
        {
            int adminId = _user.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var account = await _accountRepo.GetByIdAsync(request.AccountId);
            if (account == null)
                return Result<bool>.Failure("الحساب المالي المطلوب غير موجود.", 404);

            if (!account.IsActive)
                return Result<bool>.Failure("الحساب المالي معطّل مسبقاً.", 409);

            if (account.IsSystem)
                return Result<bool>.Failure("لا يمكن تعطيل حساب مالي أساسي محمي في النظام.", 400);

            // منع التعطيل إذا كان في الحساب رصيد مالي متبقٍ (NetBalance != 0)
            var balances = await _accountRepo.GetAccountBalancesAsync(new[] { account.AccountId });
            balances.TryGetValue(account.AccountId, out decimal currentNetBalance);

            if (currentNetBalance != 0m)
            {
                string balUnit = account.BaseCurrencyId == CurrencyConsts.YER ? " يمني" : "";
                return Result<bool>.Failure(
                    $"لا يمكن تعطيل الحساب المالي لأن رصيده الحالي ({currentNetBalance}{balUnit}) لا يساوي صفراً. قم بتحويل الرصيد لحساب آخر أولاً.", 409);
            }

            DateTime now = _dateTime.Now;
            account.IsActive = false;
            account.DeactivatedByUserId = adminId;
            account.DeactivatedDate = now;
            account.LastModified = now;
            account.UserModified = adminId;

            await _accountRepo.SaveChangesAsync();
            return Result<bool>.Success(true, 200, "تم تعطيل الحساب المالي بنجاح.");
        }
    }
}
