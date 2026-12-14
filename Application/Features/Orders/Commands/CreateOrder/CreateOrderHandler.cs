using Application.Common.Models;
using Application.Exceptions;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.Orders.Commands.CreateOrder;

public class CreateOrderHandler : IRequestHandler<CreateOrderCommand, Result<string>>
{
    private readonly IGenericRepository<Order> _orderRepo;
    private readonly IGenericRepository<Period> _periodRepo;
    private readonly ICustomerRepository _customerRepository;
    private readonly IOrderQueries _orderQueries;
    private readonly ISequenceGenerator _sequenceGenerator;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    // المحركات والخدمات الأساسية
    private readonly IExchangeRateCacheService _exchangeRateCacheService;
    private readonly IPromotionService _promotionService;
    private readonly IPricingAndTaxService _pricingAndTaxService;
    private readonly IPaymentProcessingService _paymentProcessingService;
    private readonly IInventoryService _inventoryService;
    private readonly IDateTimeProvider _dateTime;

    public CreateOrderHandler(
        IUnitOfWork unitOfWork,
        IGenericRepository<Period> periodRepo,
        IGenericRepository<Order> orderRepo,
        ICustomerRepository customerRepo,
        ICurrentUserService currentUser,
        IPricingAndTaxService pricingAndTaxService,
        IOrderQueries orderQueries,
        IPromotionService promotionService,
        ISequenceGenerator sequenceGenerator,
        IExchangeRateCacheService exchangeRateCacheService,
        IPaymentProcessingService paymentProcessingService,
        IInventoryService inventoryService,
        IDateTimeProvider dateTime)
    {
        _unitOfWork = unitOfWork;
        _periodRepo = periodRepo;
        _orderRepo = orderRepo;
        _customerRepository = customerRepo;
        _currentUser = currentUser;
        _pricingAndTaxService = pricingAndTaxService;
        _orderQueries = orderQueries;
        _promotionService = promotionService;
        _sequenceGenerator = sequenceGenerator;
        _exchangeRateCacheService = exchangeRateCacheService;
        _paymentProcessingService = paymentProcessingService;
        _inventoryService = inventoryService;
        _dateTime = dateTime;
    }

    public async Task<Result<string>> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        // ==========================================
        // 🛡️ المرحلة 1: حماية التكرار (Idempotency Check)
        // ==========================================
        var existingOrderReceipt = await _orderRepo.GetAsync(
            predicate: o => o.IdempotencyKey == request.IdempotencyKey,
            selector: o => o.ReceiptNumber
        );

        if (existingOrderReceipt != null)
        {
            return Result<string>.SuccessWithNote(existingOrderReceipt, true, "تم تنفيذ الطلب مسبقاً.");
        }

        // ==========================================
        // 🕵️‍♂️ المرحلة 2: التحقق من الأساسيات (Basic Validations)
        // ==========================================

        // ✅ إصلاح: حماية صريحة ضد السلة الفارغة حتى لو استُدعي الهاندلر بدون Validator
        if (request.Details == null || request.Details.Count == 0)
        {
            return Result<string>.Failure("سلة المشتريات فارغة. يجب إضافة صنف واحد على الأقل.");
        }

        // أ) فحص الوردية وملكيتها للكاشير الحالي
        var period = await _periodRepo.GetAsync(
            predicate: p => p.PeriodId == request.PeriodId,
            selector: s => new { s.IsClosed, s.IsActive, s.OpenedByUserId, LocationId = s.Register.LocationId });

        if (period == null || period.IsClosed || !period.IsActive)
        {
            return Result<string>.Failure("عفواً، وردية العمل المحددة غير صالحة أو تم إغلاقها.");
        }

        int cashierId = _currentUser.UserId;
        if (period.OpenedByUserId != cashierId)
        {
            return Result<string>.Failure("عفواً، لا يمكنك البيع على وردية (صندوق) تخص موظفاً آخر!");
        }

        // ب) فحص العميل وأهلية الدين المبدئية
        bool hasPayments = request.Payments != null && request.Payments.Any();

        if (request.CustomerId.HasValue)
        {
            var customerBasicInfo = await _customerRepository.GetAsync(
                predicate: c => c.CustomerId == request.CustomerId.Value,
                selector: c => new { c.IsActive, c.CreditLimit }
            );

            if (customerBasicInfo == null || !customerBasicInfo.IsActive)
                return Result<string>.Failure("العميل المحدد غير موجود أو حسابه موقوف.");

            if (!hasPayments && customerBasicInfo.CreditLimit <= 0)
                return Result<string>.Failure("عفواً، هذا العميل غير مصرح له بالتعامل الآجل (سقف الدين = 0).");
        }
        else if (!hasPayments)
        {
            return Result<string>.Failure("لا يمكن حفظ فاتورة آجلة (دين كامل) لزبون عابر غير مسجل!");
        }

        // =========================================================
        // 📦 المرحلة 3: دمج الأصناف المكررة وجلب البيانات وفحص أسعار الصرف
        // =========================================================

        // ✅ إصلاح: دمج أي UnitId مكرر في السلة بجمع كمياته (يمنع الرفض الخاطئ ويدعم عروض BOGO بدقة)
        var mergedDetails = request.Details
            .GroupBy(d => d.UnitId)
            .Select(g => new CreateOrderDetailCommand(g.Key, g.Sum(x => x.Quantity)))
            .ToList();

        var requestedUnitIds = mergedDetails.Select(d => d.UnitId).ToList();

        // جلب السلة المشبعة من قاعدة البيانات
        var enrichedItems = await _orderQueries.GetEnrichedItemsAsync(mergedDetails);

        // ✅ إصلاح: التحقق الدقيق عبر HashSet بدلاً من مجرد مقارنة العدد
        var returnedUnitIds = enrichedItems.Select(e => e.UnitId).ToHashSet();
        var missingIds = requestedUnitIds.Where(id => !returnedUnitIds.Contains(id)).ToList();

        if (missingIds.Count > 0)
        {
            return Result<string>.Failure($"أصناف غير متوفرة أو موقفة: {string.Join(", ", missingIds)}");
        }

        // ✅ إصلاح: ضمان عدم تمرير null كقاموس لأسعار الصرف للخدمات اللاحقة
        var activeExchangeRates = await _exchangeRateCacheService.GetActiveRatesAsync()
            ?? new Dictionary<int, decimal>();

        var paymentCurrencies = request.Payments?
            .Where(p => p.CurrencyId != CurrencyConsts.YER)
            .Select(p => p.CurrencyId)
            ?? Enumerable.Empty<int>();

        var requiredCurrencies = enrichedItems
            .Where(i => i.CurrencyID != CurrencyConsts.YER)
            .Select(i => i.CurrencyID)
            .Concat(paymentCurrencies)
            .Distinct()
            .ToList();

        if (requiredCurrencies.Count > 0)
        {
            if (activeExchangeRates.Count == 0)
            {
                return Result<string>.Failure("يوجد أصناف بعملة أجنبية، ولكن لا توجد أسعار صرف مفعلة في النظام!");
            }

            var missingCurrencies = requiredCurrencies
                .Where(c => !activeExchangeRates.TryGetValue(c, out decimal rate) || rate <= 0)
                .ToList();

            if (missingCurrencies.Count > 0)
            {
                return Result<string>.Failure($"لا يمكن إتمام الفاتورة. العملات الأجنبية التالية غير مسعرة: {string.Join(", ", missingCurrencies)}");
            }
        }

        // =========================================================
        // 🧮 المرحلة 4: تشغيل محرك العروض ومحرك التسعير والضرائب (قبل الـ Transaction)
        // =========================================================
        var promotionResult = await _promotionService.ApplyPromotionsAsync(enrichedItems, activeExchangeRates);
        if (!promotionResult.IsSuccess)
        {
            return Result<string>.Failure(promotionResult.ErrorMessage!);
        }

        var pricingResult = await _pricingAndTaxService.CalculateTotalsAsync(promotionResult.Data!, activeExchangeRates);
        if (!pricingResult.IsSuccess)
        {
            return Result<string>.Failure(pricingResult.ErrorMessage!);
        }

        var pricingData = pricingResult.Data!;

        // =========================================================
        // 🔒 المرحلة 5: فتح الـ Transaction وحفظ الفاتورة والفلوس والمخزون
        // =========================================================
        DateTime now = _dateTime.Now;

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var lockKeys = pricingData.ProcessedItems
                .Select(i => LockKeys.InventoryProduct(i.ProductId))
                .Append(LockKeys.Period(request.PeriodId))
                .ToList();

            // 🔒 قفل العميل يمنع تجاوز سقف الائتمان CreditLimit عند بيع آجل متزامن من كاشيرين
            if (request.CustomerId.HasValue)
                lockKeys.Add(LockKeys.Customer(request.CustomerId.Value));

            await _unitOfWork.AcquireLocksAsync(lockKeys, cancellationToken);

            // 🛡️ إعادة فحص أن الوردية ما زالت مفتوحة وفعالة داخل القفل (يمنع انزلاق فاتورة أثناء إغلاق الوردية!)
            if (await _periodRepo.AnyAsync(p => p.PeriodId == request.PeriodId && (p.IsClosed || !p.IsActive)))
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<string>.Failure("عفواً، وردية العمل المحددة غير صالحة أو تم إغلاقها.");
            }
            // 1. إنشاء رأس الفاتورة
            string receiptNumber = await _sequenceGenerator.GetNextReceiptNumberAsync(cancellationToken);

            var order = new Order
            {
                ReceiptNumber = receiptNumber,
                IdempotencyKey = request.IdempotencyKey,
                OrderDate = now,

                PeriodId = request.PeriodId,
                CustomerId = request.CustomerId,
                OrderTypeId = 1, // 1 = مبيعات

                TotalAmountYer = pricingData.TotalAmountYER,
                TotalCostYER = pricingData.TotalCostYER,
                TaxAmount = pricingData.TotalTaxAmountYER,
                DiscountAmount = pricingData.TotalDiscountAmountYER,

                // ✅ إصلاح: استخدام الثابت بدلاً من الرقم السحري 2
                PaymentStatusId = PaymentStatusConsts.Credit,
                OrderStatusId = 1, // 1 = مكتملة

                Notes = request.Notes,
                IsActive = true,

                CreatedAt = now,
                CreatedBy = cashierId,
                LastModified = now,
                UserModified = cashierId
            };

            // 2. إنشاء تفاصيل الفاتورة مع اللقطات التاريخية
            foreach (var item in pricingData.ProcessedItems)
            {
                order.OrderDetails.Add(new OrderDetail
                {
                    UnitId = item.UnitId,
                    Quantity = item.Quantity,
                    UnitPrice = item.UnitPrice,
                    UnitCostSnapshot = item.UnitCost,
                    CurrencyId = item.CurrencyId,
                    ExchangeRate = item.ExchangeRate,
                    IsFreeItem = item.IsFreeItem,
                    IsReturnableSnapshot = item.IsReturnable,
                    DiscountAmount = item.DiscountAmount,
                    PromoId = item.PromoId,
                    TaxClassId = item.TaxClassId,
                    TaxTypeSnapshot = item.TaxTypeSnapshot,
                    TaxValueSnapshot = item.TaxValueSnapshot,
                    TaxAmountYer = item.TaxAmountYER,
                    SubTotalBaseYer = item.SubTotalBaseYER,
                    ProfitAmountYER = item.ProfitAmountYER,
                    PiecesPerUnitSnapshot = item.PiecesPerUnit,

                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = cashierId,
                    LastModified = now,
                    UserModified = cashierId
                });
            }

            // حفظ مبدئي لتوليد OrderId داخل الترانزاكشن
            await _orderRepo.AddAsync(order);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // 3. معالجة الدفع (PaymentProcessingService)
            var paymentResult = await _paymentProcessingService.ProcessPaymentsAsync(
                orderId: order.OrderId,
                totalOrderAmountYER: order.TotalAmountYer,
                payments: request.Payments,
                periodId: request.PeriodId,
                cashierId: cashierId,
                customerId: request.CustomerId,
                notes: request.Notes ?? string.Empty, // ✅ إصلاح: تجنب null-forgiving
                activeExchangeRates: activeExchangeRates);

            if (!paymentResult.IsSuccess)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<string>.Failure(paymentResult.ErrorMessage!);
            }

            order.PaymentStatusId = paymentResult.Data!.PaymentStatusId;

            // 4. خصم المخزون (InventoryService)
            var inventoryResult = await _inventoryService.DeductStockForSaleAsync(
                order.OrderId,
                period.LocationId,
                cashierId,
                pricingData.ProcessedItems);

            if (!inventoryResult.IsSuccess)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<string>.Failure(inventoryResult.ErrorMessage!);
            }

            // 5. الحفظ النهائي والاعتماد (Commit)
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            return Result<string>.Success(order.ReceiptNumber,201, "تم إنشاء فاتورة المبيعات بنجاح.");
        }
        catch (ConcurrencyConflictException ex)
        {
            try
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            }
            catch
            {
                // تجاهل فشل Rollback
            }

            return Result<string>.Failure(ex.Message, 409); // أو Result<bool> / Result<decimal> حسب نوع الهاندلر
        }
        catch (Exception ex)
        {
            // ✅ تبقى الكتلة الأصلية كما هي بدون أي حذف!
            try
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            }
            catch { }

            var concurrentReceipt = await _orderRepo.GetAsync(
                predicate: o => o.IdempotencyKey == request.IdempotencyKey,
                selector: o => o.ReceiptNumber);

            if (concurrentReceipt != null)
                return Result<string>.SuccessWithNote(concurrentReceipt, true, "تم تنفيذ الطلب مسبقاً.");

            string details = ex.InnerException?.Message ?? ex.Message;
            return Result<string>.Failure($"حدث خطأ داخلي: {details}", 500);
        }
    }
}