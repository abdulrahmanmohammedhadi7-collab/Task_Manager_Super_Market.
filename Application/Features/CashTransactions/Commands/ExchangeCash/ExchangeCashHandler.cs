using Application.Common.Models;
using Application.Exceptions;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.CashTransactions.Commands.ExchangeCash;

public class ExchangeCashHandler : IRequestHandler<ExchangeCashCommand, Result<Guid>>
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

    public ExchangeCashHandler(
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

    public async Task<Result<Guid>> Handle(ExchangeCashCommand request, CancellationToken cancellationToken)
    {
        int userId = _user.UserId;
        if (userId <= 0)
            return Result<Guid>.Failure("بيانات المستخدم غير صالحة.", 401);

        var accounts = await _accountRepo.GetAllAsync(
            selector: a => new { a.AccountId, a.AccountName, a.IsActive, a.BaseCurrencyId },
            predicate: a => a.AccountId == request.FromAccountId || a.AccountId == request.ToAccountId);

        var fromAcc = accounts.FirstOrDefault(a => a.AccountId == request.FromAccountId);
        var toAcc = accounts.FirstOrDefault(a => a.AccountId == request.ToAccountId);

        if (fromAcc == null || !fromAcc.IsActive || toAcc == null || !toAcc.IsActive)
            return Result<Guid>.Failure("أحد الحسابين الماليين غير موجود أو معطّل.", 400);

        // حماية قفل عملة الحساب (كل حساب غير الصندوق #1 يلتزم بعملته الأساسية فقط!)
        if (fromAcc.AccountId != SystemAccountConsts.MainCashAccountId && request.FromCurrencyId != fromAcc.BaseCurrencyId)
            return Result<Guid>.Failure($"الحساب المرسِل ({fromAcc.AccountName}) مخصص لعملة أخرى ولا يقبل العملة المحددة.", 400);

        if (toAcc.AccountId != SystemAccountConsts.MainCashAccountId && request.ToCurrencyId != toAcc.BaseCurrencyId)
            return Result<Guid>.Failure($"الحساب المستلِم ({toAcc.AccountName}) مخصص لعملة أخرى ولا يقبل العملة المستلمة المحددة.", 400);

        var currencies = await _currencyRepo.GetAllAsync(
            selector: c => new { c.CurrencyId, c.CurrencyCode, c.IsBase, c.IsActive },
            predicate: c => c.CurrencyId == request.FromCurrencyId || c.CurrencyId == request.ToCurrencyId);

        var fromCurr = currencies.FirstOrDefault(c => c.CurrencyId == request.FromCurrencyId);
        var toCurr = currencies.FirstOrDefault(c => c.CurrencyId == request.ToCurrencyId);

        if (fromCurr == null || !fromCurr.IsActive || toCurr == null || !toCurr.IsActive)
            return Result<Guid>.Failure("إحدى العملتين المحددتين للمصارفة غير موجودة أو معطّلة.", 400);

        var methods = await _methodCache.GetActivePaymentMethodsAsync();
        if (methods == null || !methods.TryGetValue(request.MethodId, out var methodInfo))
            return Result<Guid>.Failure("طريقة الدفع غير موجودة أو معطّلة.", 400);

        if (methodInfo.RequiresReference == true && string.IsNullOrWhiteSpace(request.ReferenceNumber))
            return Result<Guid>.Failure($"طريقة الدفع ({methodInfo.MethodName}) تتطلب رقم مرجع.", 400);

        string? cleanRef = string.IsNullOrWhiteSpace(request.ReferenceNumber) ? null : request.ReferenceNumber.Trim();
        if (cleanRef != null)
        {
            bool refExists = await _cashRepo.AnyAsync(
                c => c.MethodId == request.MethodId
                  && (c.AccountId == request.FromAccountId || c.AccountId == request.ToAccountId)
                  && c.ReferenceNumber == cleanRef
                  && c.IsActive);

            if (refExists)
                return Result<Guid>.Failure($"رقم المرجع ({cleanRef}) مستخدم مسبقاً على أحد الحسابين.", 400);
        }

        bool involvesMainDrawer = request.FromAccountId == SystemAccountConsts.MainCashAccountId
                               || request.ToAccountId == SystemAccountConsts.MainCashAccountId;

        if (involvesMainDrawer && !request.PeriodId.HasValue)
            return Result<Guid>.Failure("أي مصارفة تمسّ درج الصندوق الرئيسي تتطلب وجود وردية مفتوحة.", 400);

        if (request.PeriodId.HasValue)
        {
            bool periodOpen = await _periodRepo.AnyAsync(p => p.PeriodId == request.PeriodId.Value && p.IsActive && !p.IsClosed);
            if (!periodOpen)
                return Result<Guid>.Failure("الوردية المحددة غير صالحة أو مغلقة.", 400);
        }

        // حساب القيمة المعادلة باليمني الموحدة لطرفي المصارفة (تضمن توازن Zero-Sum باليمني وحفظ الصرف الفعلي للمصارفة!)
        decimal commonAmountYer;
        decimal fromRateUsed;
        decimal toRateUsed;

        if (fromCurr.IsBase)
        {
            // مصارفة من اليمني إلى عملة أجنبية (مثلاً 155,000 يمني -> 100 دولار)
            commonAmountYer = MoneyCalculator.RoundDecimal(request.FromAmount);
            fromRateUsed = 1m;
            toRateUsed = Math.Round(commonAmountYer / request.ToAmount, 4);
        }
        else if (toCurr.IsBase)
        {
            // مصارفة من عملة أجنبية إلى اليمني (مثلاً 100 دولار -> 155,000 يمني)
            commonAmountYer = MoneyCalculator.RoundDecimal(request.ToAmount);
            fromRateUsed = Math.Round(commonAmountYer / request.FromAmount, 4);
            toRateUsed = 1m;
        }
        else
        {
            // مصارفة بين عملتين أجنبيتين (مثلاً سعودي -> دولار) عبر سعر الصرف النشط للعملة المرسلة
            var rates = await _exchangeRateCache.GetActiveRatesAsync() ?? new Dictionary<int, decimal>();
            if (!rates.TryGetValue(fromCurr.CurrencyId, out fromRateUsed) || fromRateUsed <= 0m)
                return Result<Guid>.Failure($"لا يوجد سعر صرف مفعل للعملة ({fromCurr.CurrencyCode}) لإتمام المصارفة.", 400);

            commonAmountYer = MoneyCalculator.RoundDecimal(request.FromAmount * fromRateUsed);
            toRateUsed = Math.Round(commonAmountYer / request.ToAmount, 4);
        }

        bool isForeignNonDrawerFrom = request.FromAccountId != SystemAccountConsts.MainCashAccountId
                                   && fromAcc.BaseCurrencyId != CurrencyConsts.YER;
        decimal neededFromCheck = isForeignNonDrawerFrom ? MoneyCalculator.RoundDecimal(request.FromAmount) : commonAmountYer;

        decimal initialAvailableFrom = (request.FromAccountId == SystemAccountConsts.MainCashAccountId && request.PeriodId.HasValue)
            ? await _accountRepo.GetPeriodCashDrawerBalanceAsync(request.PeriodId.Value, cancellationToken)
            : (await _accountRepo.GetAccountBalancesAsync(new[] { request.FromAccountId })).GetValueOrDefault(request.FromAccountId);

        if (neededFromCheck > initialAvailableFrom)
            return Result<Guid>.Failure(
                $"الرصيد المتاح في ({fromAcc.AccountName}) وهو ({initialAvailableFrom}) لا يكفي لصرف ({neededFromCheck}).", 400);

        DateTime now = _dateTime.Now;
        Guid transferGroupId = Guid.NewGuid();
        string baseNote = string.IsNullOrWhiteSpace(request.Notes)
            ? $"مصارفة من ({fromAcc.AccountName}: {request.FromAmount} {fromCurr.CurrencyCode}) إلى ({toAcc.AccountName}: {request.ToAmount} {toCurr.CurrencyCode})"
            : request.Notes.Trim();

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var lockKeys = new List<string>
            {
                LockKeys.FinancialAccount(request.FromAccountId),
                LockKeys.FinancialAccount(request.ToAccountId)
            };
            if (request.PeriodId.HasValue)
                lockKeys.Add(LockKeys.Period(request.PeriodId.Value));

            await _unitOfWork.AcquireLocksAsync(lockKeys, cancellationToken);

            if (request.PeriodId.HasValue && await _periodRepo.AnyAsync(
                p => p.PeriodId == request.PeriodId.Value && (p.IsClosed || !p.IsActive)))
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<Guid>.Failure("الوردية المحددة غير صالحة أو مغلقة.", 400);
            }

            decimal availableFrom = (request.FromAccountId == SystemAccountConsts.MainCashAccountId && request.PeriodId.HasValue)
                ? await _accountRepo.GetPeriodCashDrawerBalanceAsync(request.PeriodId.Value, cancellationToken)
                : (await _accountRepo.GetAccountBalancesAsync(new[] { request.FromAccountId })).GetValueOrDefault(request.FromAccountId);

            if (neededFromCheck > availableFrom)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<Guid>.Failure(
                    $"الرصيد المتاح في ({fromAcc.AccountName}) وهو ({availableFrom}) لا يكفي لصرف ({neededFromCheck}).", 400);
            }

            // 1) سطر الخروج من الحساب المرسل بعملته
            await _cashRepo.AddAsync(new CashTransaction
            {
                PeriodId = request.PeriodId,
                TransferGroupId = transferGroupId,
                CurrencyId = request.FromCurrencyId,
                MethodId = request.MethodId,
                AccountId = request.FromAccountId,
                TransactionType = TransactionTypes.Transfer,
                CashFlowDirection = CashFlowDirections.Out,
                IsIncome = false,
                OriginalAmount = MoneyCalculator.RoundDecimal(request.FromAmount),
                ExchangeRateUsed = fromRateUsed,
                AmountYer = commonAmountYer,
                TransactionDate = now,
                ReferenceNumber = cleanRef,
                Notes = baseNote,
                IsActive = true,
                CreatedAt = now,
                CreatedBy = userId,
                LastModified = now,
                UserModified = userId
            });

            // 2) سطر الدخول للحساب المستلم بعملته
            await _cashRepo.AddAsync(new CashTransaction
            {
                PeriodId = request.PeriodId,
                TransferGroupId = transferGroupId,
                CurrencyId = request.ToCurrencyId,
                MethodId = request.MethodId,
                AccountId = request.ToAccountId,
                TransactionType = TransactionTypes.Transfer,
                CashFlowDirection = CashFlowDirections.In,
                IsIncome = true,
                OriginalAmount = MoneyCalculator.RoundDecimal(request.ToAmount),
                ExchangeRateUsed = toRateUsed,
                AmountYer = commonAmountYer,
                TransactionDate = now,
                ReferenceNumber = cleanRef,
                Notes = baseNote,
                IsActive = true,
                CreatedAt = now,
                CreatedBy = userId,
                LastModified = now,
                UserModified = userId
            });

            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            return Result<Guid>.Success(
                transferGroupId,
                201,
                $"تمت المصارفة بنجاح: ({request.FromAmount} {fromCurr.CurrencyCode}) → ({request.ToAmount} {toCurr.CurrencyCode}).");
        }
        catch (ConcurrencyConflictException ex)
        {
            try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
            return Result<Guid>.Failure(ex.Message, 409);
        }
        catch (Exception ex)
        {
            try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
            return Result<Guid>.Failure($"حدث خطأ داخلي أثناء تنفيذ المصارفة: {ex.Message}", 500);
        }
    }
}