using Application.Common.Models;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.CashTransactions.Commands.RecordCapitalMovement
{

    public class RecordCapitalMovementCommandHandler : IRequestHandler<RecordCapitalMovementCommand, Result<int>>
    {
        private readonly IGenericRepository<CashTransaction> _cashRepo;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly IGenericRepository<Period> _periodRepo;
        private readonly IFinancialAccountRepository _accountRepo;
        private readonly IPaymentMethodCacheService _methodCache;
        private readonly IExchangeRateCacheService _exchangeRateCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public RecordCapitalMovementCommandHandler(
            IGenericRepository<CashTransaction> cashRepo,
            IGenericRepository<Currency> currencyRepo,
            IGenericRepository<Period> periodRepo,
            IFinancialAccountRepository accountRepo,
            IPaymentMethodCacheService methodCache,
            IExchangeRateCacheService exchangeRateCache,
            IDateTimeProvider dateTime,
            ICurrentUserService user)
        {
            _cashRepo = cashRepo;
            _currencyRepo = currencyRepo;
            _periodRepo = periodRepo;
            _accountRepo = accountRepo;
            _methodCache = methodCache;
            _exchangeRateCache = exchangeRateCache;
            _dateTime = dateTime;
            _user = user;
        }

        public async Task<Result<int>> Handle(RecordCapitalMovementCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<int>.Failure("بيانات المستخدم غير صالحة.", 401);

            var account = await _accountRepo.GetAsync(
                a => a.AccountId == request.AccountId && a.IsActive,
                a => new { a.AccountId, a.AccountName });

            if (account == null)
                return Result<int>.Failure("الحساب المالي غير موجود أو معطّل.", 400);

            var methods = await _methodCache.GetActivePaymentMethodsAsync();
            if (!methods.TryGetValue(request.MethodId, out var methodInfo))
                return Result<int>.Failure("طريقة الدفع غير موجودة أو معطّلة.", 400);

            if (methodInfo.RequiresReference == true && string.IsNullOrWhiteSpace(request.ReferenceNumber))
                return Result<int>.Failure($"طريقة الدفع ({methodInfo.MethodName}) تتطلب رقم مرجع.", 400);

            if (request.AccountId == SystemAccountConsts.MainCashAccountId)
            {
                if (!request.PeriodId.HasValue || request.PeriodId.Value <= 0)
                    return Result<int>.Failure("عند التعامل مع درج الصندوق الرئيسي يجب وجود وردية مفتوحة.", 400);

                bool periodOpen = await _periodRepo.AnyAsync(p => p.PeriodId == request.PeriodId.Value && p.IsActive && !p.IsClosed);
                if (!periodOpen)
                    return Result<int>.Failure("الوردية المحددة غير صالحة أو مغلقة.", 400);
            }

            var currency = await _currencyRepo.GetAsync(
                c => c.CurrencyId == request.CurrencyId && c.IsActive,
                c => new { c.CurrencyId, c.IsBase });

            if (currency == null)
                return Result<int>.Failure("العملة المحددة غير موجودة أو معطّلة.", 400);

            decimal exchangeRate = 1m;
            if (!currency.IsBase)
            {
                if (request.ExchangeRate.HasValue)
                    exchangeRate = request.ExchangeRate.Value;
                else
                {
                    var rates = await _exchangeRateCache.GetActiveRatesAsync();
                    if (!rates.TryGetValue(request.CurrencyId, out exchangeRate) || exchangeRate <= 0m)
                        return Result<int>.Failure("لا يوجد سعر صرف مفعل لهذه العملة.", 400);
                }
            }

            decimal amountYER = MoneyCalculator.RoundDecimal(request.OriginalAmount * exchangeRate);

            // في حالة السحب (OUT) نفحص كفاية الرصيد
            if (!request.IsDeposit)
            {
                var balances = await _accountRepo.GetAccountBalancesAsync(new[] { request.AccountId });
                balances.TryGetValue(request.AccountId, out decimal availableYER);

                if (amountYER > availableYER)
                    return Result<int>.Failure($"الرصيد المتاح في ({account.AccountName}) وهو ({availableYER} يمني) لا يكفي لسحب ({amountYER} يمني).", 400);
            }

            DateTime now = _dateTime.Now;

            var transaction = new CashTransaction
            {
                PeriodId = request.PeriodId,
                CurrencyId = request.CurrencyId,
                MethodId = request.MethodId,
                AccountId = request.AccountId,
                TransactionType = TransactionTypes.Capital,
                CashFlowDirection = request.IsDeposit ? CashFlowDirections.In : CashFlowDirections.Out,
                IsIncome = request.IsDeposit,
                OriginalAmount = request.OriginalAmount,
                ExchangeRateUsed = exchangeRate,
                AmountYer = amountYER,
                TransactionDate = now,
                ReferenceNumber = string.IsNullOrWhiteSpace(request.ReferenceNumber) ? null : request.ReferenceNumber.Trim(),
                Notes = request.Notes.Trim(),
                IsActive = true,
                CreatedAt = now,
                CreatedBy = userId,
                LastModified = now,
                UserModified = userId
            };

            await _cashRepo.AddAsync(transaction);
            await _cashRepo.SaveChangesAsync();

            string actionText = request.IsDeposit ? "إيداع رأس مال" : "سحب شخصي/رأس مال";
            return Result<int>.Success(transaction.TransactionId, 201, $"تم تسجيل {actionText} بمبلغ ({amountYER} يمني) في ({account.AccountName}) بنجاح.");
        }
    }
}
