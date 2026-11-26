using Application.Common.Models;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.CashTransactions.Commands.TransferCash
{
    public class TransferCashCommandHandler : IRequestHandler<TransferCashCommand, Result<Guid>>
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

        public TransferCashCommandHandler(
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

        public async Task<Result<Guid>> Handle(TransferCashCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<Guid>.Failure("بيانات المستخدم غير صالحة.", 401);

            var accounts = await _accountRepo.GetAllAsync(
                selector: a => new { a.AccountId, a.AccountName, a.IsActive },
                predicate: a => a.AccountId == request.FromAccountId || a.AccountId == request.ToAccountId);

            var fromAcc = accounts.FirstOrDefault(a => a.AccountId == request.FromAccountId);
            var toAcc = accounts.FirstOrDefault(a => a.AccountId == request.ToAccountId);

            if (fromAcc == null || !fromAcc.IsActive || toAcc == null || !toAcc.IsActive)
                return Result<Guid>.Failure("أحد الحسابين الماليين غير موجود أو معطّل.", 400);

            var methods = await _methodCache.GetActivePaymentMethodsAsync();
            if (!methods.TryGetValue(request.MethodId, out var methodInfo))
                return Result<Guid>.Failure("طريقة الدفع غير موجودة أو معطّلة.", 400);

            if (methodInfo.RequiresReference == true && string.IsNullOrWhiteSpace(request.ReferenceNumber))
                return Result<Guid>.Failure($"طريقة الدفع ({methodInfo.MethodName}) تتطلب رقم مرجع.", 400);

            bool involvesMainDrawer = request.FromAccountId == SystemAccountConsts.MainCashAccountId
                                   || request.ToAccountId == SystemAccountConsts.MainCashAccountId;

            if (involvesMainDrawer)
            {
                if (!request.PeriodId.HasValue || request.PeriodId.Value <= 0)
                    return Result<Guid>.Failure("أي تحويل يمسّ درج الصندوق الرئيسي يتطلب وجود وردية مفتوحة.", 400);

                bool periodOpen = await _periodRepo.AnyAsync(p => p.PeriodId == request.PeriodId.Value && p.IsActive && !p.IsClosed);
                if (!periodOpen)
                    return Result<Guid>.Failure("الوردية المحددة غير صالحة أو مغلقة.", 400);
            }

            var currency = await _currencyRepo.GetAsync(
                c => c.CurrencyId == request.CurrencyId && c.IsActive,
                c => new { c.CurrencyId, c.IsBase });

            if (currency == null)
                return Result<Guid>.Failure("العملة المحددة غير موجودة أو معطّلة.", 400);

            decimal exchangeRate = 1m;
            if (!currency.IsBase)
            {
                if (request.ExchangeRate.HasValue)
                    exchangeRate = request.ExchangeRate.Value;
                else
                {
                    var rates = await _exchangeRateCache.GetActiveRatesAsync();
                    if (!rates.TryGetValue(request.CurrencyId, out exchangeRate) || exchangeRate <= 0m)
                        return Result<Guid>.Failure("لا يوجد سعر صرف مفعل لهذه العملة.", 400);
                }
            }

            decimal amountYER = MoneyCalculator.RoundDecimal(request.OriginalAmount * exchangeRate);

            // فحص كفاية الرصيد في الحساب المرسِل
            var balances = await _accountRepo.GetAccountBalancesAsync(new[] { request.FromAccountId });
            balances.TryGetValue(request.FromAccountId, out decimal availableFromYER);

            if (amountYER > availableFromYER)
                return Result<Guid>.Failure(
                    $"الرصيد المتاح في ({fromAcc.AccountName}) وهو ({availableFromYER} يمني) لا يكفي لتحويل ({amountYER} يمني).", 400);

            string? cleanRef = string.IsNullOrWhiteSpace(request.ReferenceNumber) ? null : request.ReferenceNumber.Trim();
            DateTime now = _dateTime.Now;
            Guid transferGroupId = Guid.NewGuid();
            string baseNote = string.IsNullOrWhiteSpace(request.Notes)
                ? $"تحويل مالي من ({fromAcc.AccountName}) إلى ({toAcc.AccountName})"
                : request.Notes.Trim();

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                // 1. سطر الخروج من الحساب المرسِل (OUT / IsIncome = false)
                await _cashRepo.AddAsync(new CashTransaction
                {
                    PeriodId = request.PeriodId,
                    TransferGroupId = transferGroupId,
                    CurrencyId = request.CurrencyId,
                    MethodId = request.MethodId,
                    AccountId = request.FromAccountId,
                    TransactionType = TransactionTypes.Transfer,
                    CashFlowDirection = CashFlowDirections.Out,
                    IsIncome = false,
                    OriginalAmount = request.OriginalAmount,
                    ExchangeRateUsed = exchangeRate,
                    AmountYer = amountYER,
                    TransactionDate = now,
                    ReferenceNumber = cleanRef,
                    Notes = baseNote,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = userId,
                    LastModified = now,
                    UserModified = userId
                });

                // 2. سطر الدخول للحساب المستلِم (IN / IsIncome = true)
                await _cashRepo.AddAsync(new CashTransaction
                {
                    PeriodId = request.PeriodId,
                    TransferGroupId = transferGroupId,
                    CurrencyId = request.CurrencyId,
                    MethodId = request.MethodId,
                    AccountId = request.ToAccountId,
                    TransactionType = TransactionTypes.Transfer,
                    CashFlowDirection = CashFlowDirections.In,
                    IsIncome = true,
                    OriginalAmount = request.OriginalAmount,
                    ExchangeRateUsed = exchangeRate,
                    AmountYer = amountYER,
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
                    $"تم التحويل المالي بنجاح من ({fromAcc.AccountName}) إلى ({toAcc.AccountName}) بمبلغ ({amountYER} يمني).");
            }
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                return Result<Guid>.Failure($"حدث خطأ أثناء تنفيذ التحويل المالي: {ex.Message}", 500);
            }
        }
    }
}
