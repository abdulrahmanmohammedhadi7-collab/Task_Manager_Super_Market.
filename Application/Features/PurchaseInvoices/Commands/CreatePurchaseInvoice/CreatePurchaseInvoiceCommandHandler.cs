using Application.Common.Models;
using Application.Exceptions;
using Application.Interfaces.Models;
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

            // 1. فحص عدم التكرار (Idempotency Check)
            var existingInvoiceNumber = await _invoiceRepo.GetAsync(
                predicate: i => i.IdempotencyKey == request.IdempotencyKey,
                selector: i => i.InvoiceNumber);

            if (existingInvoiceNumber != null)
                return Result<string>.SuccessWithNote(existingInvoiceNumber, true, "تم تسجيل فاتورة المشتريات هذه مسبقاً.");

            // 2. الفحوصات الأساسية الموحّدة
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

            decimal exchangeRate = 1m;
            if (!currency.IsBase)
            {
                if (request.ExchangeRate.HasValue)
                {
                    // ✅ إصلاح: حماية ضد سعر صرف <= 0
                    if (request.ExchangeRate.Value <= 0m)
                        return Result<string>.Failure("سعر الصرف يجب أن يكون أكبر من الصفر.", 400);

                    exchangeRate = request.ExchangeRate.Value;
                }
                else
                {
                    var activeRates = await _exchangeRateCache.GetActiveRatesAsync() ?? new Dictionary<int, decimal>();
                    if (!activeRates.TryGetValue(request.CurrencyId, out exchangeRate) || exchangeRate <= 0m)
                        return Result<string>.Failure("لا يوجد سعر صرف مفعل حالياً لهذه العملة؛ يرجى إدخال سعر الصرف أو تحديثه.", 400);
                }
            }

            // فحص الوردية: إلزامي عند الدفع من الصندوق الرئيسي (1)، وممنوع تمرير <= 0
            var payments = request.Payments ?? Array.Empty<CreatePurchasePaymentItemDto>();
            bool hasMainDrawerPayment = payments.Any(p => p.AccountId == SystemAccountConsts.MainCashAccountId);

            // ✅ إصلاح: رفض PeriodId <= 0 إذا تم إرساله لمنع خطأ Foreign Key في SQL
            if (request.PeriodId.HasValue && request.PeriodId.Value <= 0)
                return Result<string>.Failure("رقم الوردية المحدد غير صالح.", 400);

            if (hasMainDrawerPayment && !request.PeriodId.HasValue)
                return Result<string>.Failure("عند الدفع من درج الصندوق الرئيسي، يجب وجود وردية مفتوحة (PeriodId).", 400);

            if (request.PeriodId.HasValue)
            {
                var periodInfo = await _periodRepo.GetAsync(
                    predicate: p => p.PeriodId == request.PeriodId.Value,
                    selector: p => new { p.IsActive, p.IsClosed, p.OpenedByUserId });

                if (periodInfo == null || !periodInfo.IsActive || periodInfo.IsClosed)
                    return Result<string>.Failure("الوردية المحددة غير صالحة أو مغلقة.", 400);

                if (hasMainDrawerPayment && periodInfo.OpenedByUserId != userId)
                    return Result<string>.Failure("لا يمكنك الصرف من درج الصندوق الرئيسي على وردية تخص كاشيراً آخر.", 403);
            }

            // 3. استدعاء خدمة التسعير والحسابات
            var pricingResult = await _pricingService.CalculateTotalsAsync(request.Items, payments, exchangeRate);
            if (!pricingResult.IsSuccess || pricingResult.Data == null)
                // ✅ إصلاح الخطأ الحرج: استخدام ErrorMessage بدلاً من Message
                return Result<string>.Failure(pricingResult.ErrorMessage ?? "فشل حساب إجماليات فاتورة المشتريات.", pricingResult.StatusCode);

            var calc = pricingResult.Data;

            // 4. فتح الترانزاكشن وتنسيق خدمتي المخزون والدفع واعتماد الفاتورة
            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                DateTime now = _dateTime.Now;

                var lockKeys = calc.ProcessedItems
                     .Select(i => LockKeys.InventoryProduct(i.ProductId))
                     .Concat(payments.Select(p => LockKeys.FinancialAccount(p.AccountId)))
                     .ToList();

                if (request.PeriodId.HasValue)
                    lockKeys.Add(LockKeys.Period(request.PeriodId.Value));

                await _unitOfWork.AcquireLocksAsync(lockKeys, cancellationToken);

                if (request.PeriodId.HasValue && await _periodRepo.AnyAsync(
                    p => p.PeriodId == request.PeriodId.Value && (p.IsClosed || !p.IsActive)))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<string>.Failure("الوردية المحددة غير صالحة أو مغلقة.", 400);
                }

                string invoiceNumber = await _sequenceGenerator.GetNextPurchaseInvoiceNumberAsync(cancellationToken);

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

                await _inventoryService.ApplyInventoryAndCostingAsync(
                    invoice,
                    calc.ProcessedItems,
                    request.LocationId,
                    userId,
                    now);

                await _invoiceRepo.AddAsync(invoice);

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
                        // ✅ إصلاح الخطأ الحرج: استخدام ErrorMessage بدلاً من Message
                        return Result<string>.Failure(paymentResult.ErrorMessage ?? "فشل تسجيل الدفعات الفورية.", paymentResult.StatusCode);
                    }
                }

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<string>.Success(
                    invoiceNumber,
                    201,
                    $"تم حفظ فاتورة المشتريات ({invoiceNumber}) بنجاح وتوريد المخزون وتحديث التكلفة.");
            }

            catch (ConcurrencyConflictException ex)
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                return Result<string>.Failure(ex.Message, 409);
            }


            catch (Exception ex)
            {
                try
                {
                    await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                }
                catch
                {
                    // تجاهل خطأ التراجع لاستكمال فحص التزامن
                }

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