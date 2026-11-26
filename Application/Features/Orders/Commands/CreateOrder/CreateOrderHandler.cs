using Application.Common.Models;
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
    // 🌟 المحركات والخدمات التي بنيناها 🌟
    private readonly IExchangeRateCacheService _exchangeRateCacheService;
    private readonly IPromotionService _promotionService;
    private readonly IPricingAndTaxService _pricingAndTaxService;
    private readonly IPaymentProcessingService _paymentProcessingService;
    private readonly IInventoryService _inventoryService;
    private readonly IDateTimeProvider _dateTime;




    public CreateOrderHandler(

         IUnitOfWork unitOfWork,
         IGenericRepository<Period> PeriodRepo,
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
         IDateTimeProvider dateTime

        )
    {
        _unitOfWork = unitOfWork;
        _periodRepo = PeriodRepo;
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
        // نبحث هل هذا الـ Guid موجود مسبقاً في الداتا بيز

        var existingOrderReceipt = await _orderRepo.GetAsync(
            predicate: o => o.IdempotencyKey == request.IdempotencyKey,
            selector: o => o.ReceiptNumber
        );

        // إذا كانت الفاتورة موجودة، نرجع رقمها بنجاح ونتوقف هنا! (لا نكرر العمليات)
        if (existingOrderReceipt != null)
        {
            return Result<string>.SuccessWithNote(existingOrderReceipt, true, "تم تنفيذ الطلب مسبقاً.");
        }

        // ==========================================
        // 🕵️‍♂️ المرحلة 2: التحقق من الأساسيات (Basic Validations)
        // ==========================================

        // أ) فحص الوردية وملكيتها للكاشير الحالي
        var Period = await _periodRepo.GetAsync(p => p.PeriodId == request.PeriodId,
                 S => new { S.IsClosed, S.IsActive, S.OpenedByUserId, LocationId = S.Register.LocationId });

        if (Period == null || Period.IsClosed || !Period.IsActive)
        {
            return Result<string>.Failure("عفواً، وردية العمل المحددة غير صالحة أو تم إغلاقها.");
        }

        int cashierId = _currentUser.UserId;
        if (Period.OpenedByUserId != cashierId)
            return Result<string>.Failure("عفواً، لا يمكنك البيع على وردية (صندوق) تخص موظفاً آخر!");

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

            // إذا لم يدفع شيئاً (دين كامل) وكان سقفه الائتماني صفر -> نرفض فوراً!
            if (!hasPayments && customerBasicInfo.CreditLimit <= 0)
                return Result<string>.Failure("عفواً، هذا العميل غير مصرح له بالتعامل الآجل (سقف الدين = 0).");
        }
        else if (!hasPayments)
        {
            // زبون عابر (بدون CustomerId) ولم يدفع شيئاً -> مستحيل محاسبياً!
            return Result<string>.Failure("لا يمكن حفظ فاتورة آجلة (دين كامل) لزبون عابر غير مسجل!");
        }

        // =========================================================
        // 📦 المرحلة 3: جلب الأصناف المشبعة وفحص أسعار الصرف
        // =========================================================


        var requestedUnitIds = request.Details.Select(d => d.UnitId).Distinct().ToList();

        // 1.נطلب السلة المشبعة من הـ Queries(الـ Infra)
        var enrichedItems = await _orderQueries.GetEnrichedItemsAsync(request.Details);

        // 2. 🌟 الفحص الوحدات هنا 🌟
        if (enrichedItems.Count != requestedUnitIds.Count)
        {
            var missingIds = requestedUnitIds.Except(enrichedItems.Select(e => e.UnitId));
            return Result<string>.Failure($"أصناف غير متوفرة أو موقفة: {string.Join(", ", missingIds)}");
        }


        // جلب أسعار الصرف من الكاش وفحص العملات المطلوبة (في الأصناف أو المدفوعات)
        var activeExchangeRates = await _exchangeRateCacheService.GetActiveRatesAsync();

        // 1.هل هناك عملات أجنبية في السلة أصلاً؟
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

        if (requiredCurrencies.Any())
        {
            if (activeExchangeRates == null || activeExchangeRates.Count == 0)
            {
                return Result<string>.Failure("يوجد أصناف بعملة أجنبية، ولكن لا توجد أسعار صرف مفعلة في النظام!");
            }

            // 2. נتأكد أن כל عملة أجنبية مطلوبة لها سعر متاح وأكبر من الصفر
            var missingCurrencies = requiredCurrencies.Where(c =>
                !activeExchangeRates.TryGetValue(c, out decimal rate) || rate <= 0
            ).ToList();

            if (missingCurrencies.Any())
            {
                return Result<string>.Failure($"لا يمكن إتمام الفاتورة. العملات الأجنبية التالية غير مسعرة: {string.Join(", ", missingCurrencies)}");
            }
        }

        // =========================================================
        // 🧮 المرحلة 4: تشغيل محرك العروض ومحرك التسعير والضرائب (في الرام)
        // =========================================================
        // لاحظ: نحسب كل الرياضيات قبل فتح الـ Transaction لعدم حجز قاعدة البيانات!

        // ==========================================
        // 🌟 1. استدعاء خدمة העروض 🌟
        // ==========================================
        var promotionResult = await _promotionService.ApplyPromotionsAsync(enrichedItems, activeExchangeRates);

        // فحص النتيجة: إذا كان هناك خطأ في أسعار הצرف أو قواعد העروض
        if (!promotionResult.IsSuccess)
        {
            return Result<string>.Failure(promotionResult.ErrorMessage!);
        }

        // ==========================================
        // 🌟 2. استدعاء خدمة التسعير والضرائب 🌟
        // ==========================================
        // نأخذ البيانات الصافية من النتيجة (promotionResult.Data) ونمررها
        var pricingResult = await _pricingAndTaxService.CalculateTotalsAsync(promotionResult.Data!, activeExchangeRates);

        // פحص النتيجة: إذا كان هناك خطأ في الضرائب أو סعر التكلفة
        if (!pricingResult.IsSuccess)
        {
            return Result<string>.Failure(pricingResult.ErrorMessage!);
        }

        // 🌟 الآن لدينا الفاتورة مسعرة بالكامل وجاهزة للحفظ! 🌟
        var pricingData = pricingResult.Data!;

        // =========================================================
        // 🔒 المرحلة 5: فتح الـ Transaction وحفظ الفاتورة والفلوس والمخزون
        // =========================================================

        DateTime now = _dateTime.Now;

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            
            // =========================================================
            // 🌟 1. إنشاء رأس الفاتورة (Order Header) - بدون حالة الدفع
            // =========================================================

            // ( استخدام Number Sequence Generator)
            string receiptNumber = await _sequenceGenerator.GetNextReceiptNumberAsync(cancellationToken);

            var order = new Order
            {
                // أ. البيانات الأساسية (من הـ Request)
                ReceiptNumber = receiptNumber, 
                IdempotencyKey = request.IdempotencyKey,
                OrderDate = now,

                // ب. مفاتيح الربط
                PeriodId = request.PeriodId,
                CustomerId = request.CustomerId,
                OrderTypeId = 1, // 1 = مبيعات (ثابت لأن הـ Handler مخصص للبيع)

                // ج. المبالغ الموثوقة (מن خدمة التسعير)
                TotalAmountYer = pricingData.TotalAmountYER,
                TotalCostYER = pricingData.TotalCostYER,
                TaxAmount = pricingData.TotalTaxAmountYER,
                DiscountAmount = pricingData.TotalDiscountAmountYER,

                // ד. الإعدادات المحاسبية الافتراضية (ستُعدل لاحقاً بناءً על الدفع)
                PaymentStatusId = 2, // 2 = UNPAID (نفترض أنها غير مدفوعة حتى تنتهي خدمة الدفع)
                OrderStatusId = 1, // 1 = مكتملة (تم تسليم البضاعة)


                Notes = request.Notes,
                IsActive = true,

                CreatedAt = now,
                CreatedBy = cashierId,
                LastModified = now,
                UserModified = cashierId
            };



            // =========================================================
            // 🌟 2. إنشاء تفاصيل الفاتورة (Order Details)
            // =========================================================
            // نأخذ الأصناف من خدمة التسعير ونحولها لـ Entities لتدخل الداتا بيز

            foreach (var item in pricingData.ProcessedItems)
            {
                order.OrderDetails.Add(new OrderDetail
                {

                    // (ملاحظة: OrderId يُعبأ آلياً بواسطة EF Core)
                    // (ملاحظة: OriginalOrderDetailId و DamagedQuantity لا تُعبأ هنا لأنها تخص المرتجعات فقط)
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
                    PiecesPerUnitSnapshot = item.PiecesPerUnit, // 👈 حفظ معامل التحويل التاريخي وقت البيع!

                    IsActive = true,

                    CreatedAt = now,
                    CreatedBy = cashierId,
                    LastModified = now,
                    UserModified = cashierId


                });
            }

            // 4. حفظ مبدئي للفاتورة لتوليد (order.OrderId) داخل الترانزاكشن
            await _orderRepo.AddAsync(order);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // ==========================================
            // 💳 3. استدعاء خدمة الدفع (PaymentProcessingService)
            // ==========================================

            var paymentResult = await _paymentProcessingService.ProcessPaymentsAsync(
           orderId: order.OrderId,
           totalOrderAmountYER: order.TotalAmountYer,
           payments: request.Payments,
           periodId: request.PeriodId,
           cashierId: cashierId,
           customerId: request.CustomerId,
           notes: request.Notes!,
           activeExchangeRates: activeExchangeRates); // (مررنا الكاش المجلوب مسبقاً)

            // אם خدمة الدفع رفضت العملية (بسبب حد ائتمان، أو بيانات ناقصة)
            if (!paymentResult.IsSuccess)
            {
                // إذا فشل الدفع (مثلاً تجاوز سقف الدين)، نلغي الفاتورة فوراً!
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<string>.Failure(paymentResult.ErrorMessage!);
            }

            // تحديث حالة الدفع في الفاتورة (مدفوع=1 / آجل=2 / جزئي=3)
            order.PaymentStatusId = paymentResult.Data!.PaymentStatusId; 

            // =========================================================
            // 🌟 4. معالجة المخزون (Inventory Service)
            // =========================================================

             var inventoryResult = await _inventoryService.DeductStockForSaleAsync(order.OrderId,Period.LocationId, cashierId, pricingData.ProcessedItems);

            if (!inventoryResult.IsSuccess)
            {
                // إذا فشل خصم المخزون لأي سبب، نلغي الفاتورة والفلوس فوراً!
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<string>.Failure(inventoryResult.ErrorMessage!);
            }

            // ==========================================
            // 💾 5. الحفظ النهائي (Commit)
            // ==========================================

            // هنا نقوم بالحفظ والـ Commit في خطوة واحدة بأمان
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            return Result<string>.Success(order.ReceiptNumber);
        }
        catch (Exception ex)
        {
            await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);

            var concurrentReceipt = await _orderRepo.GetAsync(
                predicate: o => o.IdempotencyKey == request.IdempotencyKey,
                selector: o => o.ReceiptNumber);

            if (concurrentReceipt != null)
                return Result<string>.SuccessWithNote(concurrentReceipt, true, "تم تنفيذ الطلب مسبقاً.");

            return Result<string>.Failure($"حدث خطأ داخلي: {ex.Message}", 500);
        }
    }

}