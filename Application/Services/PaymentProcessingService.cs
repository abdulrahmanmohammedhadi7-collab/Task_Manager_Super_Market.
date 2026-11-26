using Application.Common.Models;
using Application.DTOs.Orders;
using Application.Features.Orders.Commands.CreateOrder;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence; // نفترض وجود IGenericRepository هنا
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;


namespace Application.Services
{
    public class PaymentProcessingService : IPaymentProcessingService
    {
        private readonly IGenericRepository<PaymentBatch> _batchRepo;
        private readonly IGenericRepository<CashTransaction> _cashTransRepo;
        private readonly IGenericRepository<PaymentAllocation> _allocationRepo;
        private readonly IPaymentMethodCacheService _paymentMethodCache; // 🌟 السحر هنا 🌟
        private readonly ICustomerRepository _CustomerRepo;
        private readonly IFinancialAccountRepository _financialAccountRepo;
        private readonly IDateTimeProvider _dateTime;


        public PaymentProcessingService(
            IGenericRepository<PaymentBatch> batchRepo,
            IGenericRepository<CashTransaction> cashTransRepo,
            IGenericRepository<PaymentAllocation> allocationRepo,
            IPaymentMethodCacheService paymentMethodCache,
            ICustomerRepository CustomerRepo,
            IFinancialAccountRepository financialAccount,
            IDateTimeProvider dateTimeProvider

           )
        {
            _batchRepo = batchRepo;
            _cashTransRepo = cashTransRepo;
            _allocationRepo = allocationRepo;
            _paymentMethodCache = paymentMethodCache;
            _CustomerRepo = CustomerRepo;
            _financialAccountRepo = financialAccount;
            _dateTime = dateTimeProvider;
        }

        public async Task<Result<PaymentProcessingResult>> ProcessPaymentsAsync(
            int orderId, decimal totalOrderAmountYER, IReadOnlyList<CreateOrderPaymentCommand>? payments,
            int periodId, int cashierId, int? customerId, string notes ,Dictionary<int, decimal> activeExchangeRates)
        {
            // =========================================================
            // 🌟 1. سيناريو الدين الكامل (المايسترو فحص الأهلية مسبقاً)
            // =========================================================

            if (payments == null || !payments.Any())
            {
                // ✅ فحص سقف الائتمان في حالة الدين الكامل أيضاً!
                var creditCheckResult = await ValidateCustomerCreditLimitAsync(customerId, totalOrderAmountYER, totalOrderAmountYER);
                if (!creditCheckResult.IsSuccess)
                    return Result<PaymentProcessingResult>.Failure(creditCheckResult.ErrorMessage!);


                // نرجع النتيجة للمايسترو فوراً (حالة الفاتورة 2 = UNPAID)
                return Result<PaymentProcessingResult>.Success(
                    new PaymentProcessingResult(
                        PaymentStatusId: PaymentStatusConsts.Credit,         // 2 = Credit (دين كامل)
                        TotalPaidYER: 0,            // لم يدفع شيئاً
                        ReturnedChangeYER: 0,       // لا يوجد باقي
                        RemainingDebtYER: totalOrderAmountYER // إجمالي الفاتورة كله

                        )
                );
            }

            // =========================================================
            // 🌟 2. تجهيز كاش طرق الدفع (Zero-Trust)
            // =========================================================

            // جلب طرق الدفع لمعرفة هل تتطلب مرجعاً أم لا)
            var paymentMethods = await _paymentMethodCache.GetActivePaymentMethodsAsync();

            // 🛡️ حماية : التأكد أن طرق الدفع   
            if (paymentMethods == null || paymentMethods.Count == 0)
                return Result<PaymentProcessingResult>.Failure("خطأ نظام: لا توجد طرق دفع مفعلة في النظام!");

            // =========================================================
            // 🌟 3. إنشاء حزمة الدفع (Payment Batch)
            // =========================================================

            DateTime now = _dateTime.Now;

            var paymentBatch = new PaymentBatch
            {
                IdempotencyKey = Guid.NewGuid(),
                PeriodID = periodId,
                CustomerID = customerId,
                SupplierId = null,
                BatchType = BatchTypes.CustomerReceipt,  // إيراد من عميل
                Notes = string.IsNullOrWhiteSpace(notes) ? $"سداد مبيعات الوردية {periodId}" : notes,  // ✅ إضافة הـ Notes (البيان المحاسبي)
                BatchDate = now,
                IsActive = true,
                CreatedAt = now,
                CreatedBy = cashierId,
                LastModified = now,
                UserModified = cashierId
            };

            // إضافة الحزمة لـ EF Core (الـ ID سيتم توليده آلياً وربطه بالسندات)
            await _batchRepo.AddAsync(paymentBatch);



            // =========================================================
            // 🌟 4. إدخال الأموال للخزينة وتخصيصها (CashTransactions & Allocations)
            // =========================================================
            decimal totalPaidBaseYER = 0;
            decimal remainingOrderAmountToAllocate = totalOrderAmountYER;

            foreach (var pay in payments)
            {
                // أ) فحص حماية (طريقة الدفع والمرجع)
                if (!paymentMethods.TryGetValue(pay.MethodId, out var method))
                {
                    return Result<PaymentProcessingResult>.Failure($"طريقة الدفع رقم {pay.MethodId} غير مفعلة أو غير موجودة.");
                }

                if (method.RequiresReference == true && string.IsNullOrWhiteSpace(pay.ReferenceNumber))
                {
                    return Result<PaymentProcessingResult>.Failure($"عفواً، طريقة الدفع ({method.MethodName}) تتطلب إدخال رقم العملية כمرجع!");
                }

                // ب) تحديد سعر الصرف (تم فحصه مسبقاً في الهاندلر)
                decimal exchangeRate = pay.CurrencyId != CurrencyConsts.YER ? activeExchangeRates[pay.CurrencyId] : 1m;


                // ج) حماية وتوجيه الحساب المالي (Financial Routing)
                int finalAccountId = pay.AccountId;

                if (pay.MethodId == PaymentMethodConsts.Cash) // 1 = كاش
                {
                    // الصندوق الرئيسي إجبارياً للكاش
                    finalAccountId = SystemAccountConsts.MainCashAccountId;
                }

                else
                {
                    // إذا كان الدفع شبكة أو تحويلاً، يجب أن تتاكد أن الحساب الذي اختاره الكاشير
                    // هو حساب "بنكي" وليس "كاش"! لكي لا يرمي فلوس الشبكة في الدرج بالخطأ.

                    // נجلب الحساب المالي מمن قاعدة البيانات Cache للحسابات)
                    var account = await _financialAccountRepo.GetAsync(

                         predicate: u => u.AccountId == pay.AccountId,

                         selector: p => new { p.IsActive, p.AccountTypeId });

                    if (account == null || !account.IsActive)
                        return Result<PaymentProcessingResult>.Failure("الحساب المالي المختار للشبكة غير موجود أو معطل.");

                    // ✅ الجديد الذي يفحص التوافق الكامل (بنك مع تحويل، شبكة مع بنك/ائتمان):
                    if (!FinancialRoutingHelper.IsAccountCompatibleWithMethod(pay.MethodId, account.AccountTypeId))
                        return Result<PaymentProcessingResult>.Failure($"الحساب المالي المختار لا يتوافق مع طريقة الدفع ({method.MethodName})!");

                    finalAccountId = pay.AccountId;
                }


                string? cleanRef = string.IsNullOrWhiteSpace(pay.ReferenceNumber) ? null : pay.ReferenceNumber.Trim();
                if (cleanRef != null)
                {
                    bool refExists = await _cashTransRepo.AnyAsync(
                        c => c.MethodId == pay.MethodId
                          && c.AccountId == finalAccountId
                          && c.ReferenceNumber == cleanRef
                          && c.IsActive);

                    if (refExists)
                        return Result<PaymentProcessingResult>.Failure(
                            $"رقم المرجع ({cleanRef}) مستخدم مسبقاً على نفس الحساب وطريقة الدفع.");
                }


                // د) حساب المبلغ المدفوع باليمني (مع التقريب لقرشين)
                decimal currentPaymentBaseYER = MoneyCalculator.RoundDecimal(pay.Amount * exchangeRate);
                totalPaidBaseYER += currentPaymentBaseYER;

                // هـ) إنشاء سند القبض (إيراد - IN)
                var cashIn = new CashTransaction
                {
                    PeriodId = periodId,
                    CurrencyId = pay.CurrencyId,

                    MethodId = pay.MethodId,
                    AccountId = finalAccountId, // درج الكاشير أو البنك

                    OrderId = orderId,
                    TransactionType = TransactionTypes.Receipt,  // سند قبض

                    IsIncome = true,             // إيراد
                    OriginalAmount = pay.Amount, // المبلغ بعملته الأصلية

                    ExchangeRateUsed = exchangeRate, // لقطة سعر الصرف
                    AmountYer = currentPaymentBaseYER,     // 🌟 إرسال المبلغ باليمني جاهزاً

                    TransactionDate = now,
                    PaymentBatch = paymentBatch, // 👈 EF Core سيربط הـ ID آلياً


                    CashFlowDirection = CashFlowDirections.In,   // تدفق نقدي للداخل

                    ReferenceNumber = cleanRef,
                    Notes = string.IsNullOrWhiteSpace(pay.Notes) ? $"سداد جزئي/كلي لفاتورة {orderId}" : pay.Notes,

                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = cashierId,
                    LastModified = now,
                    UserModified = cashierId
                };

                await _cashTransRepo.AddAsync(cashIn);

                // و) تخصيص المبلغ لسداد الفاتورة (Allocation)
                if (remainingOrderAmountToAllocate > 0)
                {
                    // נأخذ المبلغ الأصغر: إما الدفعة الحالية كامله، او ما تبقى من الفاتورة
                    decimal allocatedAmountForThisPayment = Math.Min(currentPaymentBaseYER, remainingOrderAmountToAllocate);

                    var allocation = new PaymentAllocation
                    {
                        PaymentBatch = paymentBatch,    // 1.1 الظرف الكامل الذي يحتوي كل الدفعات
                        CashTransaction = cashIn, // 👈 ربط مباشر مع السند 
                        OrderID = orderId, // رقم فاتورة المبيعات الحالية (18,000 يمني)
                        AllocatedAmount = allocatedAmountForThisPayment,// هنا وضعنا 18,000 يمني (ולيس الـ 20,500 كاملة) بفضل دالة Math.Min
                        AllocationDate = now,

                        Notes = $"تخصيص آلي من دفعة ({pay.MethodId}) لسداد الفاتورة ({orderId})",
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = cashierId,
                        LastModified = now,
                        UserModified = cashierId
                    };

                    await _allocationRepo.AddAsync(allocation);

                    // ننقص المبلغ المخصص من إجمالي الفاتورة لكي لا نتجاوزه في الدفعة القادمة
                    remainingOrderAmountToAllocate -= allocatedAmountForThisPayment;
                }
            }

            // =========================================================
            // 🌟 5. التسوية النهائية: حساب الباقي (Change) או الدين (Debt)
            // =========================================================

            decimal returnedChangeYER = 0;
            decimal remainingDebtYER = 0;
            int paymentStatusId = PaymentStatusConsts.Credit; // الحالة الافتراضية: 2 = غير مدفوع (UNPAID)

            // 🧮 الحالة الأولى: العميل دفع فلوساً أكثر من المطلوب (يستحق باقي)
            if (totalPaidBaseYER > totalOrderAmountYER)
            {
                // أ-1) حماية: يجب أن يكون هناك دفع نقدي يغطي الباقي (لا نُخرج باقي كاش على تحويل بنكي أو شبكة زائدة!)
                decimal totalCashTenderedYER = MoneyCalculator.RoundDecimal(
                    payments.Where(p => p.MethodId == PaymentMethodConsts.Cash)
                            .Sum(p => p.Amount * (p.CurrencyId != CurrencyConsts.YER ? activeExchangeRates[p.CurrencyId] : 1m)));

                returnedChangeYER = MoneyCalculator.RoundDecimal(totalPaidBaseYER - totalOrderAmountYER);

                if (returnedChangeYER > totalCashTenderedYER)
                    return Result<PaymentProcessingResult>.Failure(
                        "لا يمكن أن يتجاوز المبلغ المدفوع عبر التحويل البنكي أو الشبكة إجمالي قيمة الفاتورة.");

                // أ-2) التأكد من كفاية رصيد درج الصندوق الرئيسي (بما فيه النقد المسلم الآن) لإرجاع الباقي
                var drawerBalances = await _financialAccountRepo.GetAccountBalancesAsync(new[] { SystemAccountConsts.MainCashAccountId });
                drawerBalances.TryGetValue(SystemAccountConsts.MainCashAccountId, out decimal currentDrawerBalanceYER);

                if (returnedChangeYER > (currentDrawerBalanceYER + totalCashTenderedYER))
                    return Result<PaymentProcessingResult>.Failure(
                        $"رصيد درج الصندوق الرئيسي لا يكفي لإرجاع الباقي ({returnedChangeYER} ريال).");


                // أ) نحسب الباقي المستحق للعميل
                returnedChangeYER = totalPaidBaseYER - totalOrderAmountYER;
                paymentStatusId = PaymentStatusConsts.Paid; // 1 = مدفوعة بالكامل (PAID)

                // ب) 🌟 إنشاء "سند صرف" آلي لضبط جرد الكاشير 🌟
                // נبحث عن حساب הـ "كاش" الذي استخدمه الكاشير في الدفع، لكي نُخرج الباقي منه.

                int safeCashAccountId = SystemAccountConsts.MainCashAccountId; // 1 = AccountID الخاص بالصندوق الرئيسي في الداتا بيز

                var changeOut = new CashTransaction
                {
                    PeriodId = periodId,
                    TransactionDate = now,
                    PaymentBatch = paymentBatch, // نضعه في نفس الظرف (الحزمة)

                    CurrencyId = CurrencyConsts.YER, // الباقي يُرجع بالعملة المحلية دائماً (يمني)
                    MethodId = PaymentMethodConsts.Cash,   // يُرجع كاش
                    AccountId = safeCashAccountId, // من درج الكاشير

                    OriginalAmount = returnedChangeYER,
                    ExchangeRateUsed = 1m, // يمني לيمني = 1
                    AmountYer = returnedChangeYER,

                    // التوجيه المحاسبي (سند صرف)
                    TransactionType = TransactionTypes.Change,   // نوع العملية: باقي
                    CashFlowDirection = CashFlowDirections.Out,  // اتجاه المال: خروج من الصندوق
                    IsIncome = false,                            // ليس إيراداً (مصروف)

                    OrderId = orderId, // ربطناه بفاتورته
                    Notes = $"إرجاع باقي للعميل من فاتورة المبيعات رقم {orderId}",

                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = cashierId,
                    LastModified = now,
                    UserModified = cashierId
                };

                // حفظ سند الصرف في הـ Repository
                await _cashTransRepo.AddAsync(changeOut);

                // ج) تصحيح المبالغ المخصصة (بما أننا أرجعنا الباقي، إذن الفلوس الصافية للفاتورة هي قيمتها בדיוק)
                totalPaidBaseYER = totalOrderAmountYER;
            }


            // 🧮 الحالة الثانية: العميل دفع فلوساً أقل من المطلوب (يوجد دين)
            else if (totalPaidBaseYER < totalOrderAmountYER)
            {
                remainingDebtYER = totalOrderAmountYER - totalPaidBaseYER;

                // =========================================================
                // 🌟 حماية المخاطر (Credit Limit Check) 🌟
                // =========================================================

                // ✅ فحص سقف الائتمان للمبلغ المتبقي
                var creditCheckResult = await ValidateCustomerCreditLimitAsync(customerId, remainingDebtYER, totalOrderAmountYER);
                if (!creditCheckResult.IsSuccess)
                    return Result<PaymentProcessingResult>.Failure(creditCheckResult.ErrorMessage!);

                paymentStatusId = totalPaidBaseYER > 0 ? PaymentStatusConsts.Partial : PaymentStatusConsts.Credit; // 3 = PARTIAL, 2 = UNPAID
            }

            // 🧮 الحالة الثالثة: العميل دفع المبلغ بالضبط (بدون زيادة أو نقصان)
            else
            {
                paymentStatusId = PaymentStatusConsts.Paid; // 1 = مدفوعة بالكامل (PAID)
            }

            // =========================================================
            // 🌟 6. تغليف النتيجة وإرسالها للمايسترو (OrderHandler)
            // =========================================================

            // נضع כל الأرقام الموثوقة 100% في הـ Record 
            var resultData = new PaymentProcessingResult(
                PaymentStatusId: paymentStatusId,
                TotalPaidYER: totalPaidBaseYER,     // الصافي الذي استقر في الخزينة لصالح الفاتورة
                ReturnedChangeYER: returnedChangeYER,
                RemainingDebtYER: remainingDebtYER
            );

            // إرجاع النتيجة بنجاح!
            return Result<PaymentProcessingResult>.Success(resultData);
        }


        // =========================================================
        // 🛡️ دالة مساعدة موحدة لفحص السقف الائتماني للعميل (منع التكرار والازدواجية)
        // =========================================================
        private async Task<Result<bool>> ValidateCustomerCreditLimitAsync(
            int? customerId,
            decimal newDebtFromThisOrderYER,
            decimal totalOrderAmountYER)
        {
            if (!customerId.HasValue)
            {
                return Result<bool>.Failure("لا يمكن تسجيل فاتورة آجلة أو متبقي دين على زبون عابر (غير مسجل)!");
            }

            var customerFinancials = await _CustomerRepo.GetCustomerDetailsWithBalanceAsync(customerId.Value);

            if (customerFinancials == null || !customerFinancials.IsActive)
            {
                return Result<bool>.Failure("العميل غير موجود أو حسابه موقوف.");
            }

            // 🌟 ملاحظة عبقرية جداً:
            // لأن الفاتورة الحالية حُفظت مبدئياً في الترانزاكشن بـ PaymentStatusId = 2 قبل مناداة هذه الخدمة،
            // فإن الـ View قد جمع (totalOrderAmountYER) ضمن (NetBalance) بالفعل!
            // لذا نطرح إجمالي الفاتورة أولاً لنحصل على الرصيد السابق الحقيقي، ثم نضيف الدين الفعلي المتبقي فقط!
            decimal previousNetBalance = customerFinancials.NetBalance - totalOrderAmountYER;
            decimal totalExpectedDebtYER = previousNetBalance + newDebtFromThisOrderYER;

            if (totalExpectedDebtYER > customerFinancials.CreditLimit)
            {
                return Result<bool>.Failure(
                    $"عفواً، لا يمكن إتمام الفاتورة. الدين المتبقي ({newDebtFromThisOrderYER}) سيتجاوز الحد الائتماني المسموح للعميل. (الحد: {customerFinancials.CreditLimit}، إجمالي الديون المتوقعة: {totalExpectedDebtYER})");
            }

            return Result<bool>.Success(true);
        }
    } 

}

