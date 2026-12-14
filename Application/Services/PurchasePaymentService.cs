using Application.Common.Models;
using Application.Features.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;

namespace Application.Services
{
    public class PurchasePaymentService : IPurchasePaymentService
    {
        private readonly IFinancialAccountRepository _financialAccountRepo;
        private readonly IPaymentMethodCacheService _paymentMethodCache;
        private readonly IGenericRepository<PaymentBatch> _batchRepo;
        private readonly IGenericRepository<CashTransaction> _cashRepo;
        private readonly IGenericRepository<PaymentAllocation> _allocationRepo;

        public PurchasePaymentService(
            IFinancialAccountRepository financialAccountRepo,
            IPaymentMethodCacheService paymentMethodCache,
            IGenericRepository<PaymentBatch> batchRepo,
            IGenericRepository<CashTransaction> cashRepo,
            IGenericRepository<PaymentAllocation> allocationRepo)
        {
            _financialAccountRepo = financialAccountRepo;
            _paymentMethodCache = paymentMethodCache;
            _batchRepo = batchRepo;
            _cashRepo = cashRepo;
            _allocationRepo = allocationRepo;
        }

        public async Task<Result<bool>> ProcessImmediatePaymentsAsync(
            PurchaseInvoice invoice,
            IReadOnlyList<CreatePurchasePaymentItemDto> payments,
            int? periodId,
            int currencyId,
            decimal exchangeRate,
            int userId,
            DateTime now)
        {
            // ✅ إصلاح 1: حماية ضد القائمة null أو الفارغة وضد سعر الصرف غير الصالح
            if (payments == null || payments.Count == 0)
                return Result<bool>.Success(true);

            if (exchangeRate <= 0m)
                return Result<bool>.Failure("سعر الصرف يجب أن يكون أكبر من الصفر.", 400);

            // 1. فحص طرق الدفع، المبالغ، قاعدة الصندوق الرئيسي، وإلزامية رقم المرجع
            var activeMethods = await _paymentMethodCache.GetActivePaymentMethodsAsync();
            if (activeMethods == null || activeMethods.Count == 0)
                return Result<bool>.Failure("خطأ نظام: لا توجد طرق دفع مفعلة في النظام!", 400);

            var seenReferences = new HashSet<(int MethodId, int AccountId, string Ref)>();

            foreach (var pay in payments)
            {
                if (pay.Amount <= 0m)
                    return Result<bool>.Failure("مبلغ الدفعة يجب أن يكون أكبر من الصفر.", 400);

                // ✅ إصلاح 2: الصندوق الرئيسي رقم 1 يشترط وجود وردية مفتوحة دائماً
                if (pay.AccountId == SystemAccountConsts.MainCashAccountId && !periodId.HasValue)
                    return Result<bool>.Failure("الدفع من الصندوق الرئيسي يتطلب وجود وردية مفتوحة.", 400);

                if (!activeMethods.TryGetValue(pay.MethodId, out var methodInfo))
                    return Result<bool>.Failure($"طريقة الدفع رقم ({pay.MethodId}) غير موجودة أو معطّلة.", 400);

                if (methodInfo.RequiresReference == true && string.IsNullOrWhiteSpace(pay.ReferenceNumber))
                    return Result<bool>.Failure($"طريقة الدفع ({methodInfo.MethodName}) تتطلب إدخال رقم المرجع/السند.", 400);

                // ✅ إصلاح 3: منع تكرار رقم المرجع داخل نفس الفاتورة أو مسبقاً في قاعدة البيانات
                string? cleanRef = string.IsNullOrWhiteSpace(pay.ReferenceNumber) ? null : pay.ReferenceNumber.Trim();
                if (cleanRef != null)
                {
                    if (!seenReferences.Add((pay.MethodId, pay.AccountId, cleanRef.ToUpperInvariant())))
                        return Result<bool>.Failure($"رقم المرجع ({cleanRef}) مكرر في نفس الفاتورة على نفس الحساب وطريقة الدفع.", 400);

                    bool refExists = await _cashRepo.AnyAsync(
                        c => c.MethodId == pay.MethodId
                          && c.AccountId == pay.AccountId
                          && c.ReferenceNumber == cleanRef
                          && c.IsActive);

                    if (refExists)
                        return Result<bool>.Failure($"رقم المرجع ({cleanRef}) مستخدم مسبقاً على نفس الحساب وطريقة الدفع.", 400);
                }
            }

            var distinctAccountIds = payments.Select(p => p.AccountId).Distinct().ToList();

            var activeAccounts = await _financialAccountRepo.GetAllAsync(
                selector: a => new { a.AccountId, a.AccountTypeId, a.BaseCurrencyId },
                predicate: a => distinctAccountIds.Contains(a.AccountId) && a.IsActive);

            var activeAccountsDict = activeAccounts.ToDictionary(a => a.AccountId, a => (a.AccountTypeId, a.BaseCurrencyId));

            if (activeAccountsDict.Count != distinctAccountIds.Count)
                return Result<bool>.Failure("أحد الحسابات المالية المختارة للدفع غير موجود أو معطّل.", 400);

            foreach (var pay in payments)
            {
                var accInfo = activeAccountsDict[pay.AccountId];
                if (!FinancialRoutingHelper.IsAccountCompatibleWithMethod(pay.MethodId, accInfo.AccountTypeId))
                    return Result<bool>.Failure(
                        $"الحساب المالي رقم ({pay.AccountId}) لا يتوافق محاسبياً مع طريقة الدفع ({activeMethods[pay.MethodId].MethodName})!", 400);

                if (pay.AccountId != SystemAccountConsts.MainCashAccountId && currencyId != accInfo.BaseCurrencyId)
                    return Result<bool>.Failure(
                        $"الحساب المالي رقم ({pay.AccountId}) مخصص لعملة أخرى ولا يقبل الدفع بعملة فاتورة الشراء!", 400);
            }

            var nonDrawerAccountIds = distinctAccountIds
                .Where(id => id != SystemAccountConsts.MainCashAccountId || !periodId.HasValue)
                .ToList();

            var accountBalances = nonDrawerAccountIds.Count > 0
                ? await _financialAccountRepo.GetAccountBalancesAsync(nonDrawerAccountIds)
                : new Dictionary<int, decimal>();

            foreach (var group in payments.GroupBy(p => p.AccountId))
            {
                decimal available;
                decimal needed;
                string unitLabel;

                if (group.Key == SystemAccountConsts.MainCashAccountId && periodId.HasValue)
                {
                    needed = group.Sum(p => MoneyCalculator.RoundDecimal(p.Amount * exchangeRate));
                    available = await _financialAccountRepo.GetPeriodCashDrawerBalanceAsync(periodId.Value);
                    unitLabel = " يمني";
                }
                else
                {
                    var accInfo = activeAccountsDict[group.Key];
                    bool isYerAccount = accInfo.BaseCurrencyId == CurrencyConsts.YER;
                    needed = isYerAccount
                        ? group.Sum(p => MoneyCalculator.RoundDecimal(p.Amount * exchangeRate))
                        : MoneyCalculator.RoundDecimal(group.Sum(p => p.Amount));
                    accountBalances.TryGetValue(group.Key, out available);
                    unitLabel = isYerAccount ? " يمني" : "";
                }

                if (needed > available)
                    return Result<bool>.Failure(
                        $"الرصيد المتاح في الحساب المالي رقم ({group.Key}) وهو ({available}{unitLabel}) لا يكفي لصرف ({needed}{unitLabel}).", 400);
            }

            // 3. إنشاء حزمة دفع المورد (PaymentBatch)
            var paymentBatch = new PaymentBatch
            {
                IdempotencyKey = Guid.NewGuid(),
                PeriodID = periodId,
                CustomerID = null,
                BatchType = BatchTypes.SupplierPayment,
                SupplierId = invoice.SupplierId,
                BatchDate = now,
                Notes = $"دفعة فورية لفاتورة المشتريات رقم {invoice.InvoiceNumber}",
                IsActive = true,
                CreatedAt = now,
                CreatedBy = userId,
                LastModified = now,
                UserModified = userId
            };
            await _batchRepo.AddAsync(paymentBatch);

            // 4. إنشاء حركات الصرف (CashTransactions) وتخصيصها على الفاتورة (PaymentAllocations)
            foreach (var pay in payments)
            {
                decimal payAmountYER = MoneyCalculator.RoundDecimal(pay.Amount * exchangeRate);

                var cashTrans = new CashTransaction
                {
                    PeriodId = periodId,
                    PaymentBatch = paymentBatch,
                    CurrencyId = currencyId,
                    MethodId = pay.MethodId,
                    AccountId = pay.AccountId,
                    PurchaseInvoice = invoice,
                    TransactionType = TransactionTypes.Purchase,
                    CashFlowDirection = CashFlowDirections.Out,
                    IsIncome = false,
                    OriginalAmount = pay.Amount,
                    ExchangeRateUsed = exchangeRate,
                    AmountYer = payAmountYER,
                    TransactionDate = now,
                    ReferenceNumber = string.IsNullOrWhiteSpace(pay.ReferenceNumber) ? null : pay.ReferenceNumber.Trim(),
                    Notes = $"دفعة شراء فورية لفاتورة المشتريات رقم {invoice.InvoiceNumber}",
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = userId,
                    LastModified = now,
                    UserModified = userId
                };
                await _cashRepo.AddAsync(cashTrans);

                var allocation = new PaymentAllocation
                {
                    CashTransaction = cashTrans,
                    PaymentBatch = paymentBatch,
                    PurchaseInvoice = invoice,
                    AllocatedAmount = pay.Amount, // بعملة الفاتورة الأصلية لتطابق View_SupplierOutstandingInvoices
                    AllocationDate = now,
                    Notes = $"تخصيص فوري لفاتورة المشتريات رقم {invoice.InvoiceNumber}",
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = userId,
                    LastModified = now,
                    UserModified = userId
                };
                await _allocationRepo.AddAsync(allocation);
            }

            return Result<bool>.Success(true);
        }
    }
}