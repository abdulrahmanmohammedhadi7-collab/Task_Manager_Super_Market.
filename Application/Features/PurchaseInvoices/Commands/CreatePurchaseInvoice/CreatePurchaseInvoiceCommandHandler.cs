using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.PurchaseInvoices.Commands.CreatePurchaseInvoice
{
    public class CreatePurchaseInvoiceCommandHandler : IRequestHandler<CreatePurchaseInvoiceCommand, Result<string>>
    {
        private readonly IGenericRepository<PurchaseInvoice> _invoiceRepo;
        private readonly IGenericRepository<PurchaseInvoiceType> _invoiceTypeRepo;
        private readonly IGenericRepository<Supplier> _supplierRepo;
        private readonly ILocationRepository _locationRepo;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly IGenericRepository<Period> _periodRepo;
        private readonly IExchangeRateCacheService _exchangeRateCache;
        private readonly IPurchasePricingService _pricingService;
        private readonly IPurchaseInventoryService _inventoryService;
        private readonly IPurchasePaymentService _paymentService;
        private readonly ISequenceGenerator _sequenceGenerator;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;
        private readonly IUnitOfWork _unitOfWork;

        public CreatePurchaseInvoiceCommandHandler(
            IGenericRepository<PurchaseInvoice> invoiceRepo,
            IGenericRepository<PurchaseInvoiceType> invoiceTypeRepo,
            IGenericRepository<Supplier> supplierRepo,
            ILocationRepository locationRepo,
            IGenericRepository<Currency> currencyRepo,
            IGenericRepository<Period> periodRepo,
            IExchangeRateCacheService exchangeRateCache,
            IPurchasePricingService pricingService,
            IPurchaseInventoryService inventoryService,
            IPurchasePaymentService paymentService,
            ISequenceGenerator sequenceGenerator,
            IDateTimeProvider dateTime,
            ICurrentUserService user,
            IUnitOfWork unitOfWork)
        {
            _invoiceRepo = invoiceRepo;
            _invoiceTypeRepo = invoiceTypeRepo;
            _supplierRepo = supplierRepo;
            _locationRepo = locationRepo;
            _currencyRepo = currencyRepo;
            _periodRepo = periodRepo;
            _exchangeRateCache = exchangeRateCache;
            _pricingService = pricingService;
            _inventoryService = inventoryService;
            _paymentService = paymentService;
            _sequenceGenerator = sequenceGenerator;
            _dateTime = dateTime;
            _user = user;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<string>> Handle(CreatePurchaseInvoiceCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<string>.Failure("بيانات المستخدم غير صالحة.", 401);

            // =========================================================
            // 🛡️ 1. فحص عدم التكرار (Idempotency Check)
            // =========================================================
            var existingInvoiceNumber = await _invoiceRepo.GetAsync(
                predicate: i => i.IdempotencyKey == request.IdempotencyKey,
                selector: i => i.InvoiceNumber);

            if (existingInvoiceNumber != null)
                return Result<string>.SuccessWithNote(existingInvoiceNumber, true, "تم تسجيل فاتورة المشتريات هذه مسبقاً.");

            // =========================================================
            // 🔍 2. الفحوصات الأساسية الموحّدة (الروابط الأب + سعر الصرف من الكاش + الوردية)
            // =========================================================
            if (!await _invoiceTypeRepo.AnyAsync(t => t.InvoiceTypeId == request.InvoiceTypeId && t.IsActive))
                return Result<string>.Failure("نوع فاتورة المشتريات غير موجود أو معطّل.", 400);

            if (!await _supplierRepo.AnyAsync(s => s.SupplierId == request.SupplierId && s.IsActive))
                return Result<string>.Failure("المورد المحدد غير موجود أو معطّل.", 400);

            if (!await _locationRepo.AnyAsync(l => l.LocationId == request.LocationId && l.IsActive))
                return Result<string>.Failure("موقع/مخزن الاستلام المحدد غير موجود أو معطّل.", 400);

            var currency = await _currencyRepo.GetAsync(
                predicate: c => c.CurrencyId == request.CurrencyId && c.IsActive,
                selector: c => new { c.CurrencyId, c.IsBase });

            if (currency == null)
                return Result<string>.Failure("العملة المحددة غير موجودة أو معطّلة.", 400);

            // تحديد سعر الصرف النهائي (1 لليمني، أو المرسل، أو من ExchangeRateCacheService)
            decimal exchangeRate = 1m;
            if (!currency.IsBase)
            {
                if (request.ExchangeRate.HasValue)
                {
                    exchangeRate = request.ExchangeRate.Value;
                }
                else
                {
                    var activeRates = await _exchangeRateCache.GetActiveRatesAsync();
                    if (!activeRates.TryGetValue(request.CurrencyId, out exchangeRate) || exchangeRate <= 0m)
                        return Result<string>.Failure("لا يوجد سعر صرف مفعل حالياً لهذه العملة؛ يرجى إدخال سعر الصرف أو تحديثه.", 400);
                }
            }

            // فحص الوردية: إلزامي فقط عند وجود دفع من درج الكاشير الرئيسي (AccountId = 1)
            var payments = request.Payments ?? Array.Empty<CreatePurchasePaymentItemDto>();
            bool hasMainDrawerPayment = payments.Any(p => p.AccountId == SystemAccountConsts.MainCashAccountId);

            if (hasMainDrawerPayment && (!request.PeriodId.HasValue || request.PeriodId.Value <= 0))
                return Result<string>.Failure("عند الدفع من درج الصندوق الرئيسي، يجب وجود وردية مفتوحة (PeriodId).", 400);

            if (request.PeriodId.HasValue && request.PeriodId.Value > 0)
            {
                var periodInfo = await _periodRepo.GetAsync(
                    predicate: p => p.PeriodId == request.PeriodId.Value,
                    selector: p => new { p.IsActive, p.IsClosed, p.OpenedByUserId });

                if (periodInfo == null || !periodInfo.IsActive || periodInfo.IsClosed)
                    return Result<string>.Failure("الوردية المحددة غير صالحة أو مغلقة.", 400);

                if (hasMainDrawerPayment && periodInfo.OpenedByUserId != userId)
                    return Result<string>.Failure("لا يمكنك الصرف من درج الصندوق الرئيسي على وردية تخص كاشيراً آخر.", 403);
            }

            // =========================================================
            // 🧮 3. استدعاء الخدمة الأولى: فحص الوحدات وحساب السطور والإجماليات
            // =========================================================
            var pricingResult = await _pricingService.CalculateTotalsAsync(request.Items, payments, exchangeRate);
            if (!pricingResult.IsSuccess || pricingResult.Data == null)
                return Result<string>.Failure(pricingResult.Message ?? "فشل حساب إجماليات فاتورة المشتريات.", pricingResult.StatusCode);

            var calc = pricingResult.Data;

            // =========================================================
            // 🔒 4. فتح الترانزاكشن وتنسيق خدمتي المخزون والدفع واعتماد الفاتورة
            // =========================================================
            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                DateTime now = _dateTime.Now;
                string invoiceNumber = await _sequenceGenerator.GetNextPurchaseInvoiceNumberAsync(cancellationToken);

                // إنشاء رأس الفاتورة
                var invoice = new PurchaseInvoice
                {
                    InvoiceNumber = invoiceNumber,
                    IdempotencyKey = request.IdempotencyKey,
                    InvoiceTypeId = request.InvoiceTypeId,
                    PaymentStatusId = calc.PaymentStatusId,
                    SupplierId = request.SupplierId,
                    LocationId = request.LocationId,
                    PeriodId = request.PeriodId,
                    CurrencyId = request.CurrencyId,
                    SupplierInvoiceNo = string.IsNullOrWhiteSpace(request.SupplierInvoiceNo) ? null : request.SupplierInvoiceNo.Trim(),
                    InvoiceDate = now,
                    ExchangeRate = exchangeRate,
                    DiscountAmount = calc.TotalDiscountOriginal,
                    TaxAmount = calc.TotalTaxOriginal,
                    TotalAmount = calc.TotalAmountOriginal,
                    Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = userId,
                    LastModified = now,
                    UserModified = userId
                };

                // استدعاء الخدمة الثانية: بناء التفاصيل وتوريد المخزون وتحديث متوسط التكلفة (IAS 2)
                await _inventoryService.ApplyInventoryAndCostingAsync(
                    invoice,
                    calc.ProcessedItems,
                    request.LocationId,
                    userId,
                    now);

                await _invoiceRepo.AddAsync(invoice);

                // استدعاء الخدمة الثالثة: معالجة الدفعات الفورية (إن وجدت)
                if (payments.Count > 0)
                {
                    var paymentResult = await _paymentService.ProcessImmediatePaymentsAsync(
                        invoice,
                        payments,
                        request.PeriodId,
                        request.CurrencyId,
                        exchangeRate,
                        userId,
                        now);

                    if (!paymentResult.IsSuccess)
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        return Result<string>.Failure(paymentResult.Message ?? "فشل تسجيل الدفعات الفورية.", paymentResult.StatusCode);
                    }
                }

                // اعتماد كامل المعاملة بضربة واحدة
                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<string>.Success(
                    invoiceNumber,
                    201,
                    $"تم حفظ فاتورة المشتريات ({invoiceNumber}) بنجاح وتوريد المخزون وتحديث التكلفة.");
            }
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);

                // حماية التزامن (Race Condition) لـ IdempotencyKey
                var concurrentInvoiceNo = await _invoiceRepo.GetAsync(
                    predicate: i => i.IdempotencyKey == request.IdempotencyKey,
                    selector: i => i.InvoiceNumber);

                if (concurrentInvoiceNo != null)
                    return Result<string>.SuccessWithNote(concurrentInvoiceNo, true, "تم تسجيل فاتورة المشتريات هذه مسبقاً.");

                return Result<string>.Failure($"حدث خطأ داخلي أثناء حفظ فاتورة المشتريات: {ex.Message}", 500);
            }
        }
    }

}
