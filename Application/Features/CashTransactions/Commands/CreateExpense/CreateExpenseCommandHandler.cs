using Application.Common.Models;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.CashTransactions.Commands.CreateExpense
{
    public class CreateExpenseCommandHandler : IRequestHandler<CreateExpenseCommand, Result<int>>
    {
        private readonly IGenericRepository<CashTransaction> _cashRepo;
        private readonly IGenericRepository<ExpenseCategory> _expenseCatRepo;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly IGenericRepository<Period> _periodRepo;
        private readonly IFinancialAccountRepository _accountRepo;
        private readonly IPaymentMethodCacheService _methodCache;
        private readonly IExchangeRateCacheService _exchangeRateCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public CreateExpenseCommandHandler(
            IGenericRepository<CashTransaction> cashRepo,
            IGenericRepository<ExpenseCategory> expenseCatRepo,
            IGenericRepository<Currency> currencyRepo,
            IGenericRepository<Period> periodRepo,
            IFinancialAccountRepository accountRepo,
            IPaymentMethodCacheService methodCache,
            IExchangeRateCacheService exchangeRateCache,
            IDateTimeProvider dateTime,
            ICurrentUserService user)
        {
            _cashRepo = cashRepo;
            _expenseCatRepo = expenseCatRepo;
            _currencyRepo = currencyRepo;
            _periodRepo = periodRepo;
            _accountRepo = accountRepo;
            _methodCache = methodCache;
            _exchangeRateCache = exchangeRateCache;
            _dateTime = dateTime;
            _user = user;
        }

        public async Task<Result<int>> Handle(CreateExpenseCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<int>.Failure("بيانات المستخدم غير صالحة.", 401);

            var expCat = await _expenseCatRepo.GetAsync(
                c => c.ExpenseCategoryId == request.ExpenseCategoryId && c.IsActive,
                c => new { c.ExpenseCategoryId, c.Name });

            if (expCat == null)
                return Result<int>.Failure("فئة المصروف المحددة غير موجودة أو معطّلة.", 400);

            var methods = await _methodCache.GetActivePaymentMethodsAsync();
            if (!methods.TryGetValue(request.MethodId, out var methodInfo))
                return Result<int>.Failure("طريقة الدفع المحددة غير موجودة أو معطّلة.", 400);

            if (methodInfo.RequiresReference == true && string.IsNullOrWhiteSpace(request.ReferenceNumber))
                return Result<int>.Failure($"طريقة الدفع ({methodInfo.MethodName}) تتطلب رقم مرجع.", 400);

            var account = await _accountRepo.GetAsync(
                a => a.AccountId == request.AccountId && a.IsActive,
                a => new { a.AccountId, a.AccountName });

            if (account == null)
                return Result<int>.Failure("الحساب المالي غير موجود أو معطّل.", 400);

            // حماية درج الكاشير (1) بوردية مفتوحة ومملوكة للمستخدم
            if (request.AccountId == SystemAccountConsts.MainCashAccountId)
            {
                if (!request.PeriodId.HasValue || request.PeriodId.Value <= 0)
                    return Result<int>.Failure("عند صرف مصروف من درج الصندوق الرئيسي، يجب وجود وردية مفتوحة.", 400);

                var period = await _periodRepo.GetAsync(
                    p => p.PeriodId == request.PeriodId.Value,
                    p => new { p.IsActive, p.IsClosed, p.OpenedByUserId });

                if (period == null || !period.IsActive || period.IsClosed || period.OpenedByUserId != userId)
                    return Result<int>.Failure("الوردية المحددة غير صالحة أو مغلقة أو تخص كاشيراً آخر.", 400);
            }
            else if (request.PeriodId.HasValue && request.PeriodId.Value > 0)
            {
                bool periodValid = await _periodRepo.AnyAsync(p => p.PeriodId == request.PeriodId.Value && p.IsActive && !p.IsClosed);
                if (!periodValid)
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

            // فحص كفاية الرصيد في الحساب المالي
            var balances = await _accountRepo.GetAccountBalancesAsync(new[] { request.AccountId });
            balances.TryGetValue(request.AccountId, out decimal availableYER);

            if (amountYER > availableYER)
                return Result<int>.Failure($"الرصيد المتاح في ({account.AccountName}) وهو ({availableYER} يمني) لا يكفي لصرف ({amountYER} يمني).", 400);

            DateTime now = _dateTime.Now;

            var transaction = new CashTransaction
            {
                PeriodId = request.PeriodId,
                CurrencyId = request.CurrencyId,
                MethodId = request.MethodId,
                AccountId = request.AccountId,
                ExpenseCategoryId = request.ExpenseCategoryId, // يحقق CHK_ExpenseLogic و CK_TransactionType_SourceMatch
                TransactionType = TransactionTypes.Expense,
                CashFlowDirection = CashFlowDirections.Out,
                IsIncome = false,
                OriginalAmount = request.OriginalAmount,
                ExchangeRateUsed = exchangeRate,
                AmountYer = amountYER,
                TransactionDate = now,
                ReferenceNumber = string.IsNullOrWhiteSpace(request.ReferenceNumber) ? null : request.ReferenceNumber.Trim(),
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? $"مصروف: {expCat.Name}" : request.Notes.Trim(),
                IsActive = true,
                CreatedAt = now,
                CreatedBy = userId,
                LastModified = now,
                UserModified = userId
            };

            await _cashRepo.AddAsync(transaction);
            await _cashRepo.SaveChangesAsync();

            return Result<int>.Success(transaction.TransactionId, 201, $"تم تسجيل المصروف ({expCat.Name}) بمبلغ ({amountYER} يمني) بنجاح.");
        }
    }
}
