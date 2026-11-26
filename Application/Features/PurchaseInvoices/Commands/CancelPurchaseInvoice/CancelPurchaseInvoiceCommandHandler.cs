using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.PurchaseInvoices.Commands.CancelPurchaseInvoice
{
    /// <summary>
    /// مسؤول عن إلغاء فاتورة مشتريات وعكس جميع آثارها التشغيلية والمالية والمخزنية.
    ///
    /// المهام الرئيسية:
    /// 1. التحقق من هوية المستخدم وصلاحية البيانات المطلوبة.
    /// 2. التأكد من وجود الفاتورة وأنها لم تُلغَ مسبقاً.
    /// 3. منع الإلغاء عند وجود مرتجعات فعالة أو سندات سداد لاحقة.
    /// 4. جلب تفاصيل الفاتورة وحساب الكميات الأساسية المطلوب سحبها من المخزون.
    /// 5. التأكد من توفر الكميات في المخزن قبل تنفيذ عملية الإلغاء.
    /// 6. عكس الكميات المخزنية وتسجيل الحركات العكسية في InventoryLogs.
    /// 7. تعطيل تخصيصات الدفعات الفورية ومعاملاتها المالية ودفعاتها المجمعة.
    /// 8. تعطيل تفاصيل الفاتورة وتحديث بيانات رأس الفاتورة.
    /// 9. توثيق سبب الإلغاء والمستخدم الذي نفّذ العملية.
    /// 10. تنفيذ جميع التغييرات داخل Database Transaction لضمان اتساق البيانات.
    ///
    /// في حالة نجاح العملية يتم إرجاع نتيجة نجاح،
    /// وفي حالة حدوث خطأ يتم التراجع عن المعاملة وإرجاع نتيجة فشل.
    /// </summary>
    public class CancelPurchaseInvoiceCommandHandler : IRequestHandler<CancelPurchaseInvoiceCommand, Result<bool>>
    {
        private readonly IGenericRepository<PurchaseInvoice> _invoiceRepo;
        private readonly IGenericRepository<PurchaseInvoiceDetail> _detailRepo;
        private readonly IGenericRepository<PurchaseReturn> _returnRepo;
        private readonly IGenericRepository<PaymentAllocation> _allocationRepo;
        private readonly IGenericRepository<CashTransaction> _cashRepo;
        private readonly IGenericRepository<PaymentBatch> _batchRepo;
        private readonly IGenericRepository<ProductUnit> _unitRepo;
        private readonly IGenericRepository<InventoryBalance> _inventoryBalanceRepo;
        private readonly IGenericRepository<InventoryLog> _inventoryLogRepo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;
        private readonly IUnitOfWork _unitOfWork;

        public CancelPurchaseInvoiceCommandHandler(
            IGenericRepository<PurchaseInvoice> invoiceRepo,
            IGenericRepository<PurchaseInvoiceDetail> detailRepo,
            IGenericRepository<PurchaseReturn> returnRepo,
            IGenericRepository<PaymentAllocation> allocationRepo,
            IGenericRepository<CashTransaction> cashRepo,
            IGenericRepository<PaymentBatch> batchRepo,
            IGenericRepository<ProductUnit> unitRepo,
            IGenericRepository<InventoryBalance> inventoryBalanceRepo,
            IGenericRepository<InventoryLog> inventoryLogRepo,
            IDateTimeProvider dateTime,
            ICurrentUserService user,
            IUnitOfWork unitOfWork)
        {
            _invoiceRepo = invoiceRepo;
            _detailRepo = detailRepo;
            _returnRepo = returnRepo;
            _allocationRepo = allocationRepo;
            _cashRepo = cashRepo;
            _batchRepo = batchRepo;
            _unitRepo = unitRepo;
            _inventoryBalanceRepo = inventoryBalanceRepo;
            _inventoryLogRepo = inventoryLogRepo;
            _dateTime = dateTime;
            _user = user;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<bool>> Handle(CancelPurchaseInvoiceCommand request, CancellationToken cancellationToken)
        {
            // ==========================================
            // 1. التحقق من هوية المستخدم الحالي
            // ==========================================

            // استخراج رقم المستخدم الحالي من خدمة المستخدم المسجل دخوله.
            int userId = _user.UserId;

            // التحقق من أن رقم المستخدم صالح وأكبر من صفر.
            if (userId <= 0)

                // إيقاف العملية وإرجاع Unauthorized إذا كانت بيانات المستخدم غير صالحة.
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);


            // ==========================================
            // 2. جلب فاتورة المشتريات والتحقق من حالتها
            // ==========================================

            // جلب الفاتورة باستخدام رقمها مع تتبع التغييرات عليها داخل EF Core.
            var invoice = await _invoiceRepo.GetTrackedAsync(i => i.InvoiceId == request.InvoiceId);

            // التحقق من أن الفاتورة موجودة في قاعدة البيانات.
            if (invoice == null)

                // إرجاع Not Found إذا لم يتم العثور على الفاتورة.
                return Result<bool>.Failure("فاتورة المشتريات المطلوبة غير موجودة.", 404);

            // التحقق مما إذا كانت الفاتورة معطلة أو ملغاة مسبقاً.
            if (!invoice.IsActive)

                // منع إلغاء الفاتورة مرة أخرى وإرجاع Conflict.
                return Result<bool>.Failure("فاتورة المشتريات ملغاة مسبقاً.", 409);


            // ==========================================
            // 3. التحقق من عدم وجود مرتجعات مشتريات فعالة
            // ==========================================

            // البحث عن أي مرتجع مشتريات فعال مرتبط بفاتورة المشتريات الحالية.
            bool hasActiveReturns = await _returnRepo.AnyAsync(r => r.PurchaseInvoiceId == invoice.InvoiceId && r.IsActive);

            // التحقق مما إذا كان البحث قد وجد مرتجعات فعالة.
            if (hasActiveReturns)

                // منع إلغاء الفاتورة بسبب وجود مرتجعات فعالة مرتبطة بها.
                return Result<bool>.Failure("لا يمكن إلغاء فاتورة المشتريات لوجود مرتجعات مشتريات فعالة مرتبطة بها.", 409);


            // ==========================================
            // 4. التحقق من عدم وجود سندات سداد لاحقة
            // ==========================================

            // البحث عن تخصيصات الدفعات الفعالة المرتبطة بالفاتورة،
            // والتي ترتبط بمعاملات نقدية فعالة من نوع PAYMENT.
            bool hasSubsequentPayments = await _allocationRepo.AnyAsync(
                a => a.PurchaseInvoiceID == invoice.InvoiceId
                  && a.IsActive
                  && a.CashTransaction.IsActive
                  && a.CashTransaction.TransactionType == TransactionTypes.Payment);

            // التحقق مما إذا كانت هناك سندات سداد لاحقة مرتبطة بالفاتورة.
            if (hasSubsequentPayments)

                // منع الإلغاء وإبلاغ المستخدم بضرورة إلغاء سندات السداد أولاً.
                return Result<bool>.Failure("لا يمكن إلغاء الفاتورة لوجود سندات سداد لاحقة مرتبطة بها؛ قم بإلغاء سندات السداد أولاً.", 409);

            // 2-ب. حماية الورديات المغلقة: منع الإلغاء إذا خرجت دفعة من درج الكاشير ضمن وردية تم إغلاقها وجردها
            if (invoice.PeriodId.HasValue)
            {
                bool hasClosedDrawerPayment = await _cashRepo.AnyAsync(
                    ct => ct.PurchaseInvoiceId == invoice.InvoiceId
                       && ct.IsActive
                       && ct.AccountId == SystemAccountConsts.MainCashAccountId
                       && ct.Period != null
                       && ct.Period.IsClosed);

                if (hasClosedDrawerPayment)
                {
                    return Result<bool>.Failure(
                        "لا يمكن إلغاء هذه الفاتورة لأنها تحتوي على دفعة نقدية من درج الكاشير ضمن وردية مغلقة؛ حفاظاً على جرد الوردية، استخدم مرتجع المشتريات بدلاً من الإلغاء.", 409);
                }
            }

            // ==========================================
            // 5. جلب تفاصيل الفاتورة وتجهيز بيانات المنتجات
            // ==========================================

            // جلب جميع تفاصيل الفاتورة الفعالة مع تتبع التغييرات عليها.
            var details = await _detailRepo.GetListTrackedAsync(d => d.InvoiceId == invoice.InvoiceId && d.IsActive);

            if (details.Count == 0)
                return Result<bool>.Failure("فاتورة المشتريات لا تحتوي على أصناف فعالة لعكسها.", 400);

            // استخراج أرقام الوحدات الموجودة في تفاصيل الفاتورة وإزالة التكرارات.
            var unitIds = details.Select(d => d.UnitId).Distinct().ToList();

            // جلب بيانات الوحدات المطلوبة فقط من قاعدة البيانات،
            // مع استخراج رقم الوحدة ورقم المنتج واسم المنتج.
            var unitsInfo = await _unitRepo.GetAllAsync(
                selector: u => new { u.UnitId, u.ProductId, ProductName = u.Product.Name },
                predicate: u => unitIds.Contains(u.UnitId));

            // تحويل بيانات الوحدات إلى Dictionary بحيث يكون UnitId هو المفتاح.
            var unitsDict = unitsInfo.ToDictionary(u => u.UnitId);


            // ==========================================
            // 6. حساب إجمالي الكميات الأساسية لكل منتج
            // ==========================================

            // تجميع تفاصيل الفاتورة حسب رقم المنتج.
            var baseQtyToDeductPerProduct = details
                .GroupBy(d => unitsDict[d.UnitId].ProductId)

                // إنشاء قاموس يحتوي على رقم المنتج وإجمالي الكمية الأساسية المطلوب سحبها.
                .ToDictionary(
                    g => g.Key,

                    // حساب الكمية الأساسية لكل سطر باستخدام:
                    // (الكمية + كمية البونص) × عدد الحبات داخل الوحدة.
                    // ثم جمع الكميات وتقريب الناتج إلى ثلاث خانات عشرية.
                    g => Math.Round(g.Sum(d => (d.Quantity + d.BonusQuantity) * d.PiecesPerUnitSnapshot), 3));

            // استخراج أرقام المنتجات من مفاتيح قاموس الكميات.
            var productIds = baseQtyToDeductPerProduct.Keys.ToList();


            // ==========================================
            // 7. بدء معاملة قاعدة البيانات
            // ==========================================

            // بدء Database Transaction لتجميع جميع التغييرات
            // وتنفيذها كوحدة واحدة أو التراجع عنها عند حدوث خطأ.
            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                // الحصول على التاريخ والوقت الحالي مرة واحدة لاستخدامه في جميع التحديثات.
                DateTime now = _dateTime.Now;


                // ==========================================
                // 8. التحقق من توفر الكميات في المخزن
                // ==========================================

                // جلب أرصدة المنتجات المطلوبة من المخزن المرتبط بفاتورة المشتريات.
                var balances = await _inventoryBalanceRepo.GetListTrackedAsync(
                    b => b.LocationId == invoice.LocationId && productIds.Contains(b.ProductId));

                // تحويل أرصدة المخزون إلى Dictionary بحيث يكون ProductId هو المفتاح.
                var balancesDict = balances.ToDictionary(b => b.ProductId);


                // المرور على إجمالي الكميات المطلوبة لكل منتج.
                foreach (var kvp in baseQtyToDeductPerProduct)
                {
                    // محاولة الحصول على سجل رصيد المنتج من القاموس.
                    balancesDict.TryGetValue(kvp.Key, out var bal);

                    // استخراج الكمية المتاحة، وإذا لم يوجد سجل رصيد تكون الكمية المتاحة صفراً.
                    decimal available = bal?.Quantity ?? 0m;


                    // مقارنة الكمية المتاحة بالكمية المطلوب سحبها.
                    if (available < kvp.Value)
                    {
                        // التراجع عن المعاملة لأن المخزون غير كافٍ لإلغاء الفاتورة.
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);

                        // استخراج اسم المنتج المرتبط برقم المنتج الحالي.
                        string prodName = unitsInfo.First(u => u.ProductId == kvp.Key).ProductName;

                        // إرجاع رسالة توضح اسم المنتج والكمية المتاحة والكمية المطلوب سحبها.
                        return Result<bool>.Failure(
                            $"لا يمكن إلغاء فاتورة الشراء لأن الصنف ({prodName}) قد تم التصرف بجزء منه أو بيعه (المتاح: {available} حبة، المطلوب سحبه: {kvp.Value} حبة).", 409);
                    }
                }


                // ==========================================
                // 9. عكس المخزون وتسجيل الحركات العكسية
                // ==========================================

                // المرور على جميع تفاصيل فاتورة المشتريات الفعالة.
                foreach (var detail in details)
                {
                    // استخراج بيانات الوحدة والمنتج المرتبطين بسطر الفاتورة الحالي.
                    var uInfo = unitsDict[detail.UnitId];

                    // حساب الكمية الأساسية المطلوب سحبها من المخزون،
                    // مع إضافة كمية البونص وضرب الناتج في عدد الحبات داخل الوحدة.
                    decimal baseQty = Math.Round((detail.Quantity + detail.BonusQuantity) * detail.PiecesPerUnitSnapshot, 3);

                    // الحصول على رصيد المنتج في المخزن من قاموس الأرصدة.
                    var balance = balancesDict[uInfo.ProductId];

                    // خصم الكمية الأساسية من رصيد المنتج وتقريب الناتج إلى ثلاث خانات عشرية.
                    balance.Quantity = Math.Round(balance.Quantity - baseQty, 3);

                    // تحديث تاريخ ووقت آخر تعديل على رصيد المخزون.
                    balance.LastModified = now;

                    // تسجيل رقم المستخدم الذي أجرى آخر تعديل على رصيد المخزون.
                    balance.UserModified = userId;


                    // إضافة سجل حركة مخزنية عكسية إلى InventoryLogs.
                    await _inventoryLogRepo.AddAsync(new InventoryLog
                    {
                        // تسجيل رقم الوحدة المرتبطة بسطر الفاتورة.
                        UnitId = detail.UnitId,

                        // ربط حركة المخزون بفاتورة المشتريات التي يتم إلغاؤها.
                        PurchaseInvoiceId = invoice.InvoiceId,

                        // تسجيل رقم المخزن الذي تمت عليه عملية الخصم.
                        LocationId = invoice.LocationId,

                        // تسجيل الكمية المسحوبة بقيمة سالبة.
                        ChangeQuantity = -baseQty,

                        // تسجيل رصيد المنتج بعد تنفيذ عملية الخصم.
                        BalanceAfterChange = balance.Quantity,

                        // تحديد نوع الحركة المخزنية باستخدام سبب الإرجاع أو الإخراج المحدد في الثوابت.
                        ReasonTypeId = InventoryReasonConsts.ReturnOut,

                        // تسجيل تاريخ ووقت الحركة المخزنية.
                        LogDate = now,

                        // تحديد أن سجل الحركة المخزنية فعال.
                        IsActive = true,

                        // تسجيل تاريخ إنشاء سجل الحركة.
                        CreatedAt = now,

                        // تسجيل المستخدم الذي أنشأ سجل الحركة.
                        CreatedBy = userId,

                        // تسجيل تاريخ آخر تعديل على سجل الحركة.
                        LastModified = now,

                        // تسجيل المستخدم الذي أجرى آخر تعديل على سجل الحركة.
                        UserModified = userId
                    });


                    // تعطيل سطر تفاصيل الفاتورة حتى لا يُحتسب ضمن التفاصيل الفعالة.
                    detail.IsActive = false;

                    // تسجيل رقم المستخدم الذي قام بتعطيل سطر التفاصيل.
                    detail.DeactivatedByUserId = userId;

                    // تسجيل تاريخ ووقت تعطيل سطر التفاصيل.
                    detail.DeactivatedDate = now;

                    // تحديث تاريخ آخر تعديل على سطر التفاصيل.
                    detail.LastModified = now;

                    // تسجيل المستخدم الذي أجرى آخر تعديل على سطر التفاصيل.
                    detail.UserModified = userId;
                }


                // ==========================================
                // 10. تعطيل تخصيصات الدفعات الفورية
                // ==========================================

                // جلب جميع تخصيصات الدفعات الفعالة المرتبطة بفاتورة المشتريات.
                var immediateAllocations = await _allocationRepo.GetListTrackedAsync(
                    a => a.PurchaseInvoiceID == invoice.InvoiceId && a.IsActive);

                // التحقق من وجود تخصيصات دفعات مرتبطة بالفاتورة.
                if (immediateAllocations.Count > 0)
                {
                    // استخراج أرقام المعاملات النقدية المرتبطة بالتخصيصات وإزالة التكرارات.
                    var transIds = immediateAllocations.Select(a => a.TransactionID).Distinct().ToList();

                    // استخراج أرقام دفعات الدفع المجمعة المرتبطة بالتخصيصات وإزالة التكرارات.
                    var batchIds = immediateAllocations.Select(a => a.PaymentBatchID).Distinct().ToList();


                    // جلب المعاملات النقدية الفعالة التي تتطابق أرقامها مع المعاملات المستخرجة.
                    var transactions = await _cashRepo.GetListTrackedAsync(ct => transIds.Contains(ct.TransactionId) && ct.IsActive);

                    // جلب دفعات الدفع المجمعة الفعالة التي تتطابق أرقامها مع الأرقام المستخرجة.
                    var batches = await _batchRepo.GetListTrackedAsync(pb => batchIds.Contains(pb.PaymentBatchID) && pb.IsActive == true);


                    // المرور على جميع تخصيصات الدفعات المرتبطة بالفاتورة.
                    foreach (var a in immediateAllocations)
                    {
                        // تعطيل تخصيص الدفعة.
                        a.IsActive = false;

                        // تسجيل المستخدم الذي قام بتعطيل تخصيص الدفعة.
                        a.DeactivatedByUserID = userId;

                        // تسجيل تاريخ ووقت تعطيل تخصيص الدفعة.
                        a.DeactivatedDate = now;

                        // تحديث تاريخ آخر تعديل على تخصيص الدفعة.
                        a.LastModified = now;

                        // تسجيل المستخدم الذي أجرى آخر تعديل على تخصيص الدفعة.
                        a.UserModified = userId;
                    }


                    // المرور على جميع المعاملات النقدية المرتبطة بالتخصيصات.
                    foreach (var ct in transactions)
                    {
                        // تعطيل المعاملة النقدية.
                        ct.IsActive = false;

                        // تسجيل المستخدم الذي قام بتعطيل المعاملة النقدية.
                        ct.DeactivatedByUserId = userId;

                        // تسجيل تاريخ ووقت تعطيل المعاملة النقدية.
                        ct.DeactivatedDate = now;

                        // تحديث تاريخ آخر تعديل على المعاملة النقدية.
                        ct.LastModified = now;

                        // تسجيل المستخدم الذي أجرى آخر تعديل على المعاملة النقدية.
                        ct.UserModified = userId;
                    }


                    // المرور على جميع دفعات الدفع المجمعة المرتبطة بالتخصيصات.
                    foreach (var pb in batches)
                    {
                        // تعطيل دفعة الدفع المجمعة.
                        pb.IsActive = false;

                        // تسجيل المستخدم الذي قام بتعطيل دفعة الدفع المجمعة.
                        pb.DeactivatedByUserID = userId;

                        // تسجيل تاريخ ووقت تعطيل دفعة الدفع المجمعة.
                        pb.DeactivatedDate = now;

                        // تحديث تاريخ آخر تعديل على دفعة الدفع المجمعة.
                        pb.LastModified = now;

                        // تسجيل المستخدم الذي أجرى آخر تعديل على دفعة الدفع المجمعة.
                        pb.UserModified = userId;
                    }
                }


                // ==========================================
                // 11. تعطيل رأس الفاتورة وتوثيق سبب الإلغاء
                // ==========================================

                // تعطيل رأس فاتورة المشتريات لمنع اعتبارها فاتورة فعالة.
                invoice.IsActive = false;

                // تسجيل المستخدم الذي قام بإلغاء الفاتورة.
                invoice.DeactivatedByUserId = userId;

                // تسجيل تاريخ ووقت إلغاء الفاتورة.
                invoice.DeactivatedDate = now;

                // تحديث تاريخ آخر تعديل على الفاتورة.
                invoice.LastModified = now;

                // تسجيل المستخدم الذي أجرى آخر تعديل على الفاتورة.
                invoice.UserModified = userId;


                // التحقق من أن سبب الإلغاء المرسل ليس فارغاً أو مكوناً من مسافات فقط.
                if (!string.IsNullOrWhiteSpace(request.Reason))
                {
                    // إنشاء ملاحظة تحتوي على سبب إلغاء الفاتورة بعد إزالة المسافات الزائدة من البداية والنهاية.
                    string cancelNote = $"[إلغاء فاتورة الشراء]: {request.Reason.Trim()}";

                    // إضافة ملاحظة الإلغاء إلى الملاحظات السابقة،
                    // أو تعيينها كملاحظة جديدة إذا لم تكن هناك ملاحظات سابقة.
                    invoice.Notes = string.IsNullOrWhiteSpace(invoice.Notes) ? cancelNote : $"{invoice.Notes} | {cancelNote}";
                }


                // ==========================================
                // 12. حفظ جميع التغييرات وإنهاء المعاملة
                // ==========================================

                // حفظ جميع التغييرات في قاعدة البيانات وإنهاء Database Transaction.
                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                // إرجاع نتيجة نجاح تؤكد إلغاء الفاتورة وعكس أرصدتها.
                return Result<bool>.Success(true, 200, $"تم إلغاء فاتورة المشتريات ({invoice.InvoiceNumber}) وعكس أرصدتها بنجاح.");
            }

            // ==========================================
            // 13. معالجة الأخطاء والتراجع عن المعاملة
            // ==========================================

            catch (Exception ex)
            {
                // التراجع عن جميع التغييرات التي تمت داخل المعاملة عند حدوث استثناء.
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);

                // إرجاع نتيجة فشل برمز 500 مع رسالة الخطأ.
                return Result<bool>.Failure($"حدث خطأ داخلي أثناء إلغاء فاتورة المشتريات: {ex.Message}", 500);
            }
        }
    }
}