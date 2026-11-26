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

        public async Task<Result<bool>> ProcessImmediatePaymentsAsync(PurchaseInvoice invoice,
            IReadOnlyList<CreatePurchasePaymentItemDto> payments,
            int? periodId,
            int currencyId,
            decimal exchangeRate,
            int userId,
            DateTime now)
        {
            if (payments.Count == 0)
                return Result<bool>.Success(true);

            // 1. فحص طرق الدفع وإلزامية رقم المرجع من الكاش (RAM)
            var activeMethods = await _paymentMethodCache.GetActivePaymentMethodsAsync();

            foreach (var pay in payments)
            {
                if (!activeMethods.TryGetValue(pay.MethodId, out var methodInfo))
                    return Result<bool>.Failure($"طريقة الدفع رقم ({pay.MethodId}) غير موجودة أو معطّلة.", 400);

                if (methodInfo.RequiresReference == true && string.IsNullOrWhiteSpace(pay.ReferenceNumber))
                    return Result<bool>.Failure($"طريقة الدفع ({methodInfo.MethodName}) تتطلب إدخال رقم المرجع/السند.", 400);
            }

            // 2. فحص فعالية الحسابات المالية وكفاية رصيد كل حساب باليمني (قبل الصرف)
            var distinctAccountIds = payments.Select(p => p.AccountId).Distinct().ToList();

            var activeAccounts = await _financialAccountRepo.GetAllAsync(
                selector: a => a.AccountId,
                predicate: a => distinctAccountIds.Contains(a.AccountId) && a.IsActive);

            if (activeAccounts.Count != distinctAccountIds.Count)
                return Result<bool>.Failure("أحد الحسابات المالية المختارة للدفع غير موجود أو معطّل.", 400);

            var accountBalancesYER = await _financialAccountRepo.GetAccountBalancesAsync(distinctAccountIds);

            // نجمع المبالغ المسحوبة من نفس الحساب (في حال وُجدت دفعتان من نفس الحساب)
            foreach (var group in payments.GroupBy(p => p.AccountId))
            {
                decimal neededYER = MoneyCalculator.RoundDecimal(group.Sum(p => p.Amount * exchangeRate));
                accountBalancesYER.TryGetValue(group.Key, out decimal availableYER);

                if (neededYER > availableYER)
                    return Result<bool>.Failure(
                        $"الرصيد المتاح في الحساب المالي رقم ({group.Key}) وهو ({availableYER} يمني) لا يكفي لصرف ({neededYER} يمني).", 400);
            }

            // 3. إنشاء حزمة دفع المورد (PaymentBatch)
            var paymentBatch = new PaymentBatch
            {
                IdempotencyKey = Guid.NewGuid(),
                PeriodID = periodId,
                CustomerID = null,
                BatchType = BatchTypes.SupplierPayment,
                SupplierId = invoice.SupplierId,// تاكد منه لاحقا في الفحص حق اليونت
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
                    PurchaseInvoice = invoice,                    // يحقق CK_OnlyOneOrZeroSource و CK_TransactionType_SourceMatch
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
                    AllocatedAmount = pay.Amount,                 // بعملة الفاتورة الأصلية لتطابق View_SupplierOutstandingInvoices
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
