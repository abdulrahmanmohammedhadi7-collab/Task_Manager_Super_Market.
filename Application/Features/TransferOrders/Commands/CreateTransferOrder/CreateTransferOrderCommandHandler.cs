

using Application.Common.Models;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.TransferOrders.Commands.CreateTransferOrder
{

    public class CreateTransferOrderCommandHandler : IRequestHandler<CreateTransferOrderCommand, Result<string>>
    {
        private readonly ITransferOrderRepository _transferRepo;
        private readonly ILocationRepository _locationRepo;
        private readonly IGenericRepository<ProductUnit> _unitRepo;
        private readonly IGenericRepository<ProductPriceHistory> _priceHistoryRepo;
        private readonly IGenericRepository<InventoryBalance> _inventoryBalanceRepo;
        private readonly IGenericRepository<InventoryLog> _inventoryLogRepo;
        private readonly ISequenceGenerator _sequenceGenerator;
        private readonly ICurrentUserService _user;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IDateTimeProvider _dateTime;


        public CreateTransferOrderCommandHandler(
            ITransferOrderRepository transferRepo,
            ILocationRepository locationRepo,
            IGenericRepository<ProductUnit> unitRepo,
            IGenericRepository<ProductPriceHistory> priceHistoryRepo,
            IGenericRepository<InventoryBalance> inventoryBalanceRepo,
            IGenericRepository<InventoryLog> inventoryLogRepo,
            ISequenceGenerator sequenceGenerator,
            ICurrentUserService user,
            IUnitOfWork unitOfWork,
            IDateTimeProvider dateTime)
        {
            _transferRepo = transferRepo;
            _locationRepo = locationRepo;
            _unitRepo = unitRepo;
            _priceHistoryRepo = priceHistoryRepo;
            _inventoryBalanceRepo = inventoryBalanceRepo;
            _inventoryLogRepo = inventoryLogRepo;
            _sequenceGenerator = sequenceGenerator;
            _user = user;
            _unitOfWork = unitOfWork;
            _dateTime = dateTime;
        }

        public async Task<Result<string>> Handle(CreateTransferOrderCommand request, CancellationToken cancellationToken)
        {
            // =========================================================================
            // 🛡️ القسم 1: التحقق من الهوية، منع التكرار (Idempotency)، وفحص الموقعين
            // =========================================================================


            // البحث هل تم تنفيذ هذا الطلب سابقاً بنفس مفتاح الـ IdempotencyKey (حماية من الضغطة المزدوجة)
            var existingTransferNumber = await _transferRepo.GetAsync(
                predicate: t => t.IdempotencyKey == request.IdempotencyKey,
                selector: t => t.TransferNumber);

            // إذا وُجد سابقاً، نُرجع نفس رقم الإذن القديم فوراً دون خصم المخزون مرة أخرى
            if (existingTransferNumber != null)
            {
                return Result<string>.SuccessWithNote(existingTransferNumber,true, "تم تنفيذ إذن التحويل المخزني هذا مسبقاً.");
            }

            // جلب بيانات الموقع المرسِل والموقع المستلِم في استعلام واحد خفيف
            var locations = await _locationRepo.GetAllAsync(
                selector: l => new { l.LocationId, l.LocationName, l.IsActive },
                predicate: l => l.LocationId == request.FromLocationId || l.LocationId == request.ToLocationId);

            // استخراج بيانات الموقع المرسِل
            var fromLoc = locations.FirstOrDefault(l => l.LocationId == request.FromLocationId);
            // استخراج بيانات الموقع المستلِم
            var toLoc = locations.FirstOrDefault(l => l.LocationId == request.ToLocationId);

            // التأكد من وجود وفعالية الموقع المرسِل
            if (fromLoc == null || !fromLoc.IsActive)
                return Result<string>.Failure("الموقع المرسِل غير موجود أو معطّل حالياً.", 400);

            // التأكد من وجود وفعالية الموقع المستلِم
            if (toLoc == null || !toLoc.IsActive)
                return Result<string>.Failure("الموقع المستلِم غير موجود أو معطّل حالياً.", 400);


            // =========================================================================
            // 📦 القسم 2: جلب الوحدات، فحص فعاليتها، وحساب التكلفة الحالية للقطة التاريخية
            // =========================================================================

            // استخراج قائمة أرقام الوحدات المطلوبة بدون تكرار
            var requestedUnitIds = request.Items.Select(i => i.UnitId).Distinct().ToList();

            // جلب بيانات كل وحدة مع اسم وفعالية المنتج الأب الخاص بها
            var unitsData = await _unitRepo.GetAllAsync(
                selector: u => new
                {
                    u.UnitId,
                    u.UnitName,
                    u.IsActive,
                    u.PiecesPerUnit,
                    u.ProductId,
                    ProductName = u.Product.Name,
                    IsProductActive = u.Product.IsActive
                },
                predicate: u => requestedUnitIds.Contains(u.UnitId));

            // التأكد أن كل الوحدات المرسلة موجودة فعلاً في قاعدة البيانات
            if (unitsData.Count != requestedUnitIds.Count)
                return Result<string>.Failure("إحدى وحدات الأصناف المختارة غير موجودة.", 404);

            // تحويل الوحدات إلى قاموس (Dictionary) للوصول الفوري إليها بالـ UnitId
            var unitsDict = unitsData.ToDictionary(u => u.UnitId);

            // فحص فعالية كل وحدة وفعالية منتجها الأب
            foreach (var reqItem in request.Items)
            {
                var u = unitsDict[reqItem.UnitId];
                if (!u.IsActive || !u.IsProductActive)
                    return Result<string>.Failure($"الصنف ({u.ProductName} - {u.UnitName}) معطّل حالياً ولا يمكن تحويله.", 400);
            }

            // استخراج أرقام المنتجات المختلفة المطلوبة لجلب تكلفتها الحالية
            var distinctProductIds = unitsData.Select(u => u.ProductId).Distinct().ToList();

            // جلب التكلفة الحالية لكل وحدة مطلوبة أو لوحدتها الأساسية (PiecesPerUnit == 1) من ProductPriceHistory مباشرة
            var currentPrices = await _priceHistoryRepo.GetAllAsync(
                selector: ph => new
                {
                    ph.UnitId,
                    ph.Unit.ProductId,
                    ph.Unit.PiecesPerUnit,
                    ph.EffectiveCost
                },
                predicate: ph => ph.IsCurrent
                              && ph.IsActive == true
                              && (requestedUnitIds.Contains(ph.UnitId)
                                  || (distinctProductIds.Contains(ph.Unit.ProductId) && ph.Unit.PiecesPerUnit == 1m)));

            // قاموس بالتكلفة المسجلة مباشرة للوحدة (إن وجدت)
            var costByUnitDict = currentPrices
                .Where(p => requestedUnitIds.Contains(p.UnitId))
                .GroupBy(p => p.UnitId)
                .ToDictionary(g => g.Key, g => g.First().EffectiveCost);

            // قاموس بتكلفة الحبة الأساسية للمنتج (في حال كانت التكلفة مسجلة للوحدة الأساسية فقط)
            var baseCostByProductDict = currentPrices
                .Where(p => p.PiecesPerUnit == 1m)
                .GroupBy(p => p.ProductId)
                .ToDictionary(g => g.Key, g => g.First().EffectiveCost);


            // =========================================================================
            // 🔒 القسم 3: فتح الترانزاكشن، فحص كفاية الرصيد في المرسِل، وتوليد رقم الإذن
            // =========================================================================

            // بدء معاملة قاعدة البيانات لضمان تنفيذ الخصم والإضافة والتسجيل ككتلة واحدة
            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                // توحيد التوقيت العالمي للعملية كلها
                DateTime now = _dateTime.Now;

                // جلب أرصدة المخزون الحالية للأصناف المطلوبة في كلا الموقعين بنمط Tracked للتعديل
                var balances = await _inventoryBalanceRepo.GetListTrackedAsync(
                    b => (b.LocationId == request.FromLocationId || b.LocationId == request.ToLocationId)
                      && distinctProductIds.Contains(b.ProductId));

                // فصل أرصدة الموقع المرسِل في قاموس سريع حسب ProductId
                var fromBalancesDict = balances
                    .Where(b => b.LocationId == request.FromLocationId)
                    .ToDictionary(b => b.ProductId);

                // فصل أرصدة الموقع المستلِم في قاموس سريع حسب ProductId
                var toBalancesDict = balances
                    .Where(b => b.LocationId == request.ToLocationId)
                    .ToDictionary(b => b.ProductId);

                // تجميع إجمالي الحبات المطلوبة لكل منتج (لأن العميل قد يحول كرتوناً + حبة من نفس المنتج معاً)
                var requiredBaseQtyPerProduct = request.Items
                    .GroupBy(i => unitsDict[i.UnitId].ProductId)
                    .ToDictionary(
                        g => g.Key,
                        g => Math.Round(g.Sum(i => i.Quantity * unitsDict[i.UnitId].PiecesPerUnit), 3));

                // التأكد من وجود رصيد كافٍ في الموقع المرسِل لكل منتج قبل بدء أي تعديل
                foreach (var kvp in requiredBaseQtyPerProduct)
                {
                    int productId = kvp.Key;
                    decimal neededBaseQty = kvp.Value;

                    fromBalancesDict.TryGetValue(productId, out var fromBal);
                    decimal availableQty = fromBal?.Quantity ?? 0m;

                    // إذا الرصيد أقل من المطلوب -> نلغي المعاملة ونرجع رسالة خطأ واضحة
                    if (availableQty < neededBaseQty)
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        var productName = unitsData.First(u => u.ProductId == productId).ProductName;
                        return Result<string>.Failure(
                            $"الرصيد المتاح للصنف ({productName}) في ({fromLoc.LocationName}) هو ({availableQty}) حبة، ولا يكفي لتحويل ({neededBaseQty}) حبة!", 400);
                    }
                }

                // جلب الرقم المتسلسل الجديد لإذن التحويل من الـ Sequence (مثل TRF-0000001)
                string transferNumber = await _sequenceGenerator.GetNextTransferNumberAsync(cancellationToken);

                // إنشاء كائن رأس إذن التحويل (TransferOrder)
                var transferOrder = new TransferOrder
                {
                    TransferNumber = transferNumber,
                    IdempotencyKey = request.IdempotencyKey,
                    FromLocationId = request.FromLocationId,
                    ToLocationId = request.ToLocationId,
                    TransferDate = now,
                    Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = _user.UserId,
                    LastModified = now,
                    UserModified = _user.UserId
                };


                // =========================================================================
                // 💾 القسم 4: بناء التفاصيل، تحديث الأرصدة، توثيق InventoryLogs، والاعتماد
                // =========================================================================

                foreach (var reqItem in request.Items)
                {
                    var unitInfo = unitsDict[reqItem.UnitId];

                    // تحويل الكمية المحولة إلى وحدات أساسية (الحبات)
                    decimal baseQty = Math.Round(reqItem.Quantity * unitInfo.PiecesPerUnit, 3);

                    // تحديد التكلفة للوحدة: إن وجدت تكلفة مباشرة للوحدة نأخذها، وإلا نضرب تكلفة الحبة الأساسية × معامل التحويل
                    decimal unitCostSnapshot = 0m;
                    if (costByUnitDict.TryGetValue(reqItem.UnitId, out decimal directUnitCost) && directUnitCost > 0m)
                    {
                        unitCostSnapshot = MoneyCalculator.RoundDecimal(directUnitCost);
                    }
                    else if (baseCostByProductDict.TryGetValue(unitInfo.ProductId, out decimal baseUnitCost))
                    {
                        unitCostSnapshot = MoneyCalculator.RoundDecimal(baseUnitCost * unitInfo.PiecesPerUnit);
                    }

                    // 1) إضافة سطر الصنف إلى تفاصيل إذن التحويل مع حفظ اللقطات التاريخية
                    transferOrder.TransferDetails.Add(new TransferDetail
                    {
                        UnitId = reqItem.UnitId,
                        Quantity = reqItem.Quantity,
                        PiecesPerUnitSnapshot = unitInfo.PiecesPerUnit,
                        UnitCostSnapshot = unitCostSnapshot,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = _user.UserId,
                        LastModified = now,
                        UserModified = _user.UserId
                    });

                    // 2) خصم الكمية الأساسية من رصيد الموقع المرسِل وتحديث بيانات التعديل
                    var fromBalance = fromBalancesDict[unitInfo.ProductId];
                    fromBalance.Quantity = Math.Round(fromBalance.Quantity - baseQty, 3);
                    fromBalance.LastModified = now;
                    fromBalance.UserModified = _user.UserId;

                    // 3) تسجيل حركة خروج سالبة في الصندوق الأسود للمخزون (InventoryLogs) بسبب TRANSFER_OUT (3)
                    var logOut = new InventoryLog
                    {
                        UnitId = reqItem.UnitId,
                        Transfer = transferOrder,
                        LocationId = request.FromLocationId,
                        ChangeQuantity = -baseQty,
                        BalanceAfterChange = fromBalance.Quantity,
                        ReasonTypeId = InventoryReasonConsts.TransferOut,
                        LogDate = now,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = _user.UserId,
                        LastModified = now,
                        UserModified = _user.UserId
                    };
                    await _inventoryLogRepo.AddAsync(logOut);

                    // 4) إضافة الكمية الأساسية لرصيد الموقع المستلِم (أو إنشاء سجل رصيد جديد إذا لم يدخل هذا المنتج للموقع من قبل)
                    if (toBalancesDict.TryGetValue(unitInfo.ProductId, out var toBalance))
                    {
                        toBalance.Quantity = Math.Round(toBalance.Quantity + baseQty, 3);
                        toBalance.LastModified = now;
                        toBalance.UserModified = _user.UserId;
                    }
                    else
                    {
                        toBalance = new InventoryBalance
                        {
                            LocationId = request.ToLocationId,
                            ProductId = unitInfo.ProductId,
                            Quantity = baseQty,
                            CreatedAt = now,
                            CreatedBy = _user.UserId,
                            LastModified = now,
                            UserModified = _user.UserId
                        };
                        await _inventoryBalanceRepo.AddAsync(toBalance);
                        toBalancesDict[unitInfo.ProductId] = toBalance;
                    }

                    // 5) تسجيل حركة دخول موجبة في الصندوق الأسود للمخزون (InventoryLogs) بسبب TRANSFER_IN (6)
                    var logIn = new InventoryLog
                    {
                        UnitId = reqItem.UnitId,
                        Transfer = transferOrder,
                        LocationId = request.ToLocationId,
                        ChangeQuantity = baseQty,
                        BalanceAfterChange = toBalance.Quantity,
                        ReasonTypeId = InventoryReasonConsts.TransferIn,
                        LogDate = now,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = _user.UserId,
                        LastModified = now,
                        UserModified = _user.UserId
                    };
                    await _inventoryLogRepo.AddAsync(logIn);
                }

                // إضافة رأس إذن التحويل (ومعه تفاصيله المضافة في TransferDetails) إلى DbContext
                await _transferRepo.AddAsync(transferOrder);

                // حفظ جميع التعديلات والإضافات واعتماد المعاملة في SQL Server دفعة واحدة
                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                // إرجاع رقم إذن التحويل الجديد مع رسالة النجاح
                return Result<string>.Success(
                    data: transferNumber,
                    statusCode: 201,
                    message: $"تم تنفيذ إذن التحويل المخزني ({transferNumber}) من ({fromLoc.LocationName}) إلى ({toLoc.LocationName}) بنجاح.");
            }
            catch (Exception ex)
            {
                // التراجع الكامل عن أي تعديل عند حدوث أي خطأ مفاجئ
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);

                // فحص التزامن: ربما أُرسل نفس الـ IdempotencyKey من طلب متزامن في نفس الملي ثانية ونجح بالفعل
                var concurrentTransferNo = await _transferRepo.GetAsync(
                    predicate: t => t.IdempotencyKey == request.IdempotencyKey,
                    selector: t => t.TransferNumber);

                if (concurrentTransferNo != null)
                {
                    return Result<string>.SuccessWithNote(
                        concurrentTransferNo,
                        true,
                        "تم تنفيذ إذن التحويل المخزني هذا مسبقاً.");
                }

                return Result<string>.Failure($"حدث خطأ داخلي أثناء حفظ إذن التحويل المخزني: {ex.Message}", 500);
            }
        }
    }
}
