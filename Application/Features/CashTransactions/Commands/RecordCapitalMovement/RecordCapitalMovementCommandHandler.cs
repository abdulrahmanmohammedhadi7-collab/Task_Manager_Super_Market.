using Application.Common.Models;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.Exceptions;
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
        private readonly IUnitOfWork _unitOfWork;

        public RecordCapitalMovementCommandHandler(
            IGenericRepository<CashTransaction> cashRepo,
            IGenericRepository<Currency> currencyRepo,
            IGenericRepository<Period> periodRepo,
            IFinancialAccountRepository accountRepo,
            IPaymentMethodCacheService methodCache,
            IExchangeRateCacheService exchangeRateCache,
            IDateTimeProvider dateTime,
            ICurrentUserService user,
            IUnitOfWork unitOfWork)
        {
            _cashRepo = cashRepo;
            _currencyRepo = currencyRepo;
            _periodRepo = periodRepo;
            _accountRepo = accountRepo;
            _methodCache = methodCache;
            _exchangeRateCache = exchangeRateCache;
            _dateTime = dateTime;
            _user = user;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<int>> Handle(RecordCapitalMovementCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<int>.Failure("بيانات المستخدم غير صالحة.", 401);

            if (request.PeriodId.HasValue && request.PeriodId.Value <= 0)
                return Result<int>.Failure("رقم الوردية المحدد غير صالح.", 400);

            var account = await _accountRepo.GetAsync(
                a => a.AccountId == request.AccountId && a.IsActive,
                a => new { a.AccountId, a.AccountName, a.AccountTypeId, a.BaseCurrencyId });

            if (account == null)
                return Result<int>.Failure("الحساب المالي غير موجود أو معطّل.", 400);


            if (request.AccountId != SystemAccountConsts.MainCashAccountId && request.CurrencyId != account.BaseCurrencyId)
                return Result<int>.Failure($"الحساب المالي ({account.AccountName}) مخصص لعملة أخرى ولا يقبل هذه العملة!", 400);
          
            var methods = await _methodCache.GetActivePaymentMethodsAsync();
            if (methods == null || !methods.TryGetValue(request.MethodId, out var methodInfo))
                return Result<int>.Failure("طريقة الدفع غير موجودة أو معطّلة.", 400);

            if (!FinancialRoutingHelper.IsAccountCompatibleWithMethod(request.MethodId, account.AccountTypeId))
                return Result<int>.Failure($"الحساب المالي ({account.AccountName}) لا يتوافق محاسبياً مع طريقة الدفع ({methodInfo.MethodName})!", 400);

            if (methodInfo.RequiresReference == true && string.IsNullOrWhiteSpace(request.ReferenceNumber))
                return Result<int>.Failure($"طريقة الدفع ({methodInfo.MethodName}) تتطلب رقم مرجع.", 400);

            string? cleanRef = string.IsNullOrWhiteSpace(request.ReferenceNumber) ? null : request.ReferenceNumber.Trim();
            if (cleanRef != null)
            {
                bool refExists = await _cashRepo.AnyAsync(
                    c => c.MethodId == request.MethodId
                      && c.AccountId == request.AccountId
                      && c.ReferenceNumber == cleanRef
                      && c.IsActive);

                if (refExists)
                    return Result<int>.Failure($"رقم المرجع ({cleanRef}) مستخدم مسبقاً على نفس الحساب وطريقة الدفع.", 400);
            }

            if (request.AccountId == SystemAccountConsts.MainCashAccountId && !request.PeriodId.HasValue)
                return Result<int>.Failure("عند التعامل مع درج الصندوق الرئيسي يجب وجود وردية مفتوحة.", 400);

            if (request.PeriodId.HasValue)
            {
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
                {
                    if (request.ExchangeRate.Value <= 0m)
                        return Result<int>.Failure("سعر الصرف يجب أن يكون أكبر من الصفر.", 400);
                    exchangeRate = request.ExchangeRate.Value;
                }
                else
                {
                    var rates = await _exchangeRateCache.GetActiveRatesAsync() ?? new Dictionary<int, decimal>();
                    if (!rates.TryGetValue(request.CurrencyId, out exchangeRate) || exchangeRate <= 0m)
                        return Result<int>.Failure("لا يوجد سعر صرف مفعل لهذه العملة.", 400);
                }
            }

            decimal amountYER = MoneyCalculator.RoundDecimal(request.OriginalAmount * exchangeRate);

            bool isForeignNonDrawerAcc = request.AccountId != SystemAccountConsts.MainCashAccountId
                                      && account.BaseCurrencyId != CurrencyConsts.YER;
            decimal neededForCheck = isForeignNonDrawerAcc ? request.OriginalAmount : amountYER;
            string unitLabel = isForeignNonDrawerAcc ? "" : " يمني";


            // فحص مبدئي سريع عند السحب مع عزل درج الوردية للحساب #1
            if (!request.IsDeposit)
            {
                decimal initialAvailableYER = (request.AccountId == SystemAccountConsts.MainCashAccountId && request.PeriodId.HasValue)
                    ? await _accountRepo.GetPeriodCashDrawerBalanceAsync(request.PeriodId.Value, cancellationToken)
                    : (await _accountRepo.GetAccountBalancesAsync(new[] { request.AccountId })).GetValueOrDefault(request.AccountId);

                if (neededForCheck > initialAvailableYER)
                    return Result<int>.Failure($"الرصيد المتاح في ({account.AccountName}) وهو ({initialAvailableYER}{unitLabel}) لا يكفي لسحب ({neededForCheck}{unitLabel}).", 400);
            }

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                // 🔒 قفل الوردية (إن وُجدت) والحساب المالي لمنع السحب الزائد المتزامن
                var lockKeys = new List<string> { LockKeys.FinancialAccount(request.AccountId) };
                if (request.PeriodId.HasValue)
                    lockKeys.Add(LockKeys.Period(request.PeriodId.Value));

                await _unitOfWork.AcquireLocksAsync(lockKeys, cancellationToken);

                if (request.PeriodId.HasValue && await _periodRepo.AnyAsync(
                    p => p.PeriodId == request.PeriodId.Value && (p.IsClosed || !p.IsActive)))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<int>.Failure("الوردية المحددة غير صالحة أو مغلقة.", 400);
                }

                if (cleanRef != null && await _cashRepo.AnyAsync(
                    c => c.MethodId == request.MethodId
                      && c.AccountId == request.AccountId
                      && c.ReferenceNumber == cleanRef
                      && c.IsActive))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<int>.Failure($"رقم المرجع ({cleanRef}) مستخدم مسبقاً على نفس الحساب وطريقة الدفع.", 400);
                }

                if (!request.IsDeposit)
                {
                    decimal availableYER = (request.AccountId == SystemAccountConsts.MainCashAccountId && request.PeriodId.HasValue)
                        ? await _accountRepo.GetPeriodCashDrawerBalanceAsync(request.PeriodId.Value, cancellationToken)
                        : (await _accountRepo.GetAccountBalancesAsync(new[] { request.AccountId })).GetValueOrDefault(request.AccountId);
                    if (neededForCheck > availableYER)
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        return Result<int>.Failure($"الرصيد المتاح في ({account.AccountName}) وهو ({availableYER}{unitLabel}) لا يكفي لسحب ({neededForCheck}{unitLabel}).", 400);
                    }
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
                    ReferenceNumber = cleanRef,
                    Notes = request.Notes.Trim(),
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = userId,
                    LastModified = now,
                    UserModified = userId
                };

                await _cashRepo.AddAsync(transaction);
                await _cashRepo.SaveChangesAsync();
                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                string actionText = request.IsDeposit ? "إيداع رأس مال" : "سحب شخصي/رأس مال";
                return Result<int>.Success(transaction.TransactionId, 201, $"تم تسجيل {actionText} بمبلغ ({amountYER} يمني) في ({account.AccountName}) بنجاح.");
            }
            catch (ConcurrencyConflictException ex)
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                return Result<int>.Failure(ex.Message, 409);
            }
            catch
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                throw;
            }
        }

    }
}