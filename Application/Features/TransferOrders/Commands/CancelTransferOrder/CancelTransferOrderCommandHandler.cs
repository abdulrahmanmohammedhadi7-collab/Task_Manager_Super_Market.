using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.TransferOrders.Commands.CancelTransferOrder
{
    public class CancelTransferOrderCommandHandler : IRequestHandler<CancelTransferOrderCommand, Result<bool>>
    {
        private readonly ITransferOrderRepository _transferRepo;
        private readonly IGenericRepository<TransferDetail> _transferDetailRepo;
        private readonly ILocationRepository _locationRepo;
        private readonly IGenericRepository<ProductUnit> _unitRepo;
        private readonly IGenericRepository<InventoryBalance> _inventoryBalanceRepo;
        private readonly IGenericRepository<InventoryLog> _inventoryLogRepo;
        private readonly ICurrentUserService _user;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IDateTimeProvider _dateTime;


        public CancelTransferOrderCommandHandler(
            ITransferOrderRepository transferRepo,
            IGenericRepository<TransferDetail> transferDetailRepo,
            ILocationRepository locationRepo,
            IGenericRepository<ProductUnit> unitRepo,
            IGenericRepository<InventoryBalance> inventoryBalanceRepo,
            IGenericRepository<InventoryLog> inventoryLogRepo,
            ICurrentUserService user,
            IUnitOfWork unitOfWork,IDateTimeProvider dateTime)
        {
            _transferRepo = transferRepo;
            _transferDetailRepo = transferDetailRepo;
            _locationRepo = locationRepo;
            _unitRepo = unitRepo;
            _inventoryBalanceRepo = inventoryBalanceRepo;
            _inventoryLogRepo = inventoryLogRepo;
            _user = user;
            _unitOfWork = unitOfWork;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(CancelTransferOrderCommand request, CancellationToken cancellationToken)
        {
            // =========================================================================
            // 🛡️ القسم 1: التحقق من الهوية، جلب إذن التحويل، وفحص حالة الموقعين
            // =========================================================================

            // جلب رأس إذن التحويل بنمط Tracked لتعديله وتعطيله لاحقاً
            var transferOrder = await _transferRepo.GetTrackedAsync(t => t.TransferId == request.TransferId);

            // التأكد من وجود الإذن في قاعدة البيانات
            if (transferOrder == null)
                return Result<bool>.Failure("إذن التحويل المخزني المطلوب غير موجود.", 404);

            // منع إلغاء إذن تحويل معطّل أو ملغى مسبقاً
            if (transferOrder.IsActive != true)
                return Result<bool>.Failure("إذن التحويل المخزني ملغى مسبقاً.", 409);

            // جلب حالة الموقعين للتأكد أنهما ما زالا فعالين لإتمام عكس الحركة المخزنية بينهما
            var locations = await _locationRepo.GetAllAsync(
                selector: l => new { l.LocationId, l.LocationName, l.IsActive },
                predicate: l => l.LocationId == transferOrder.FromLocationId || l.LocationId == transferOrder.ToLocationId);

            var fromLoc = locations.FirstOrDefault(l => l.LocationId == transferOrder.FromLocationId);
            var toLoc = locations.FirstOrDefault(l => l.LocationId == transferOrder.ToLocationId);

            if (fromLoc == null || !fromLoc.IsActive || toLoc == null || !toLoc.IsActive)
                return Result<bool>.Failure("لا يمكن إلغاء إذن التحويل لأن أحد الموقعين المرتبطين به معطّل حالياً.", 400);


            // =========================================================================
            // 📦 القسم 2: جلب تفاصيل التحويل الفعالة وربطها بالمنتجات لحساب الكميات
            // =========================================================================

            // جلب جميع سطور التفاصيل الفعالة التابعة لهذا الإذن بنمط Tracked لتعطيلها
            var details = await _transferDetailRepo.GetListTrackedAsync(
                td => td.TransferId == transferOrder.TransferId && td.IsActive);

            if (details.Count == 0)
                return Result<bool>.Failure("إذن التحويل لا يحتوي على تفاصيل فعالة لعكسها.", 400);

            // استخراج أرقام الوحدات الموجودة في التفاصيل لجلب ProductId واسم المنتج لكل وحدة
            var unitIds = details.Select(d => d.UnitId).Distinct().ToList();

            var unitsInfo = await _unitRepo.GetAllAsync(
                selector: u => new
                {
                    u.UnitId,
                    u.ProductId,
                    ProductName = u.Product.Name
                },
                predicate: u => unitIds.Contains(u.UnitId));

            var unitsDict = unitsInfo.ToDictionary(u => u.UnitId);

            var missingUnitIds = unitIds.Except(unitsDict.Keys).ToList();

            if (missingUnitIds.Count > 0)
            {
                return Result<bool>.Failure("تعذر العثور على بعض الوحدات المرتبطة بتفاصيل التحويل.",409);
            }

            // تجميع إجمالي الحبات المطلوب سحبها من الموقع المستلِم وإرجاعها للمرسِل باستخدام اللقطة التاريخية PiecesPerUnitSnapshot
            var baseQtyToReversePerProduct = details
                .GroupBy(d => unitsDict[d.UnitId].ProductId)
                .ToDictionary(
                    g => g.Key,
                    g => Math.Round(g.Sum(d => d.Quantity * d.PiecesPerUnitSnapshot), 3));

            var distinctProductIds = baseQtyToReversePerProduct.Keys.ToList();


            // =========================================================================
            // 🔒 القسم 3: فتح الترانزاكشن وفحص كفاية الرصيد في الموقع المستلِم قبل العكس
            // =========================================================================

            // بدء معاملة قاعدة البيانات لضمان عكس الأرصدة وتعطيل الإذن معاً
            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                // توحيد التوقيت العالمي للعملية كلها
                DateTime now = _dateTime.Now;

                // جلب أرصدة المخزون الحالية لكلا الموقعين بنمط Tracked
                var balances = await _inventoryBalanceRepo.GetListTrackedAsync(
                    b => (b.LocationId == transferOrder.FromLocationId || b.LocationId == transferOrder.ToLocationId)
                      && distinctProductIds.Contains(b.ProductId));

                var fromBalancesDict = balances
                    .Where(b => b.LocationId == transferOrder.FromLocationId)
                    .ToDictionary(b => b.ProductId);

                var toBalancesDict = balances
                    .Where(b => b.LocationId == transferOrder.ToLocationId)
                    .ToDictionary(b => b.ProductId);

                // فحص حاسم: هل الموقع المستلِم (ToLocation) ما زال يملك الكمية الكافية لعكسها أم باع جزءاً منها؟
                foreach (var kvp in baseQtyToReversePerProduct)
                {
                    int productId = kvp.Key;
                    decimal neededToReverseQty = kvp.Value;

                    toBalancesDict.TryGetValue(productId, out var toBal);
                    decimal availableInToLocation = toBal?.Quantity ?? 0m;

                    // إذا بيع جزء من البضاعة في الموقع المستلِم نرفض الإلغاء وننبه المستخدم
                    if (availableInToLocation < neededToReverseQty)
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        string productName = unitsInfo.First(u => u.ProductId == productId).ProductName;
                        return Result<bool>.Failure(
                            $"لا يمكن إلغاء إذن التحويل لأن الصنف ({productName}) في ({toLoc.LocationName}) قد تم التصرف بجزء منه أو بيعه (الرصيد المتاح: {availableInToLocation} حبة، المطلوب إرجاعه: {neededToReverseQty} حبة).", 409);
                    }
                }


                // =========================================================================
                // 💾 القسم 4: عكس الأرصدة، توثيق InventoryLogs العكسية، وتعطيل الإذن
                // =========================================================================

                foreach (var detail in details)
                {
                    var unitInfo = unitsDict[detail.UnitId];

                    // حساب الحبات الدقيقة للسطر باستخدام اللقطة التاريخية المحفوظة وقت التحويل
                    decimal baseQty = Math.Round(detail.Quantity * detail.PiecesPerUnitSnapshot, 3);

                    // 1) خصم الكمية من الموقع المستلِم (ToLocation) الذي كان قد استلمها سابقاً
                    var toBalance = toBalancesDict[unitInfo.ProductId];
                    toBalance.Quantity = Math.Round(toBalance.Quantity - baseQty, 3);
                    toBalance.LastModified = now;
                    toBalance.UserModified = _user.UserId;

                    // تسجيل حركة خروج عكسية من الموقع المستلِم في InventoryLogs
                    var reverseLogOut = new InventoryLog
                    {
                        UnitId = detail.UnitId,
                        TransferId = transferOrder.TransferId,
                        LocationId = transferOrder.ToLocationId,
                        ChangeQuantity = -baseQty,
                        BalanceAfterChange = toBalance.Quantity,
                        ReasonTypeId = InventoryReasonConsts.TransferOut,
                        LogDate = now,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = _user.UserId,
                        LastModified = now,
                        UserModified = _user.UserId
                    };
                    await _inventoryLogRepo.AddAsync(reverseLogOut);

                    // 2) إعادة الكمية إلى الموقع المرسِل (FromLocation) الذي خرجت منه سابقاً
                    if (fromBalancesDict.TryGetValue(unitInfo.ProductId, out var fromBalance))
                    {
                        fromBalance.Quantity = Math.Round(fromBalance.Quantity + baseQty, 3);
                        fromBalance.LastModified = now;
                        fromBalance.UserModified = _user.UserId;
                    }
                    else
                    {
                        fromBalance = new InventoryBalance
                        {
                            LocationId = transferOrder.FromLocationId,
                            ProductId = unitInfo.ProductId,
                            Quantity = baseQty,
                            CreatedAt = now,
                            CreatedBy = _user.UserId,
                            LastModified = now,
                            UserModified = _user.UserId
                        };
                        await _inventoryBalanceRepo.AddAsync(fromBalance);
                        fromBalancesDict[unitInfo.ProductId] = fromBalance;
                    }

                    // تسجيل حركة دخول عكسية للموقع المرسِل في InventoryLogs
                    var reverseLogIn = new InventoryLog
                    {
                        UnitId = detail.UnitId,
                        TransferId = transferOrder.TransferId,
                        LocationId = transferOrder.FromLocationId,
                        ChangeQuantity = baseQty,
                        BalanceAfterChange = fromBalance.Quantity,
                        ReasonTypeId = InventoryReasonConsts.TransferIn,
                        LogDate = now,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = _user.UserId,
                        LastModified = now,
                        UserModified = _user.UserId
                    };
                    await _inventoryLogRepo.AddAsync(reverseLogIn);

                    // 3) تعطيل سطر تفاصيل التحويل وفق قيد CK_TransferDetails_Deactivation
                    detail.IsActive = false;
                    detail.DeactivatedByUserId = _user.UserId;
                    detail.DeactivatedDate = now;
                    detail.LastModified = now;
                    detail.UserModified = _user.UserId;
                }

                // 4) تعطيل رأس إذن التحويل وفق قيد CK_TransferOrders_Deactivation وتوثيق السبب في Notes
                transferOrder.IsActive = false;
                transferOrder.DeactivatedByUserId = _user.UserId;
                transferOrder.DeactivatedDate = now;
                transferOrder.LastModified = now;
                transferOrder.UserModified = _user.UserId;

                if (!string.IsNullOrWhiteSpace(request.Reason))
                {
                    string cancelNote = $"[إلغاء التحويل]: {request.Reason.Trim()}";
                    transferOrder.Notes = string.IsNullOrWhiteSpace(transferOrder.Notes)
                        ? cancelNote
                        : $"{transferOrder.Notes} | {cancelNote}";
                }

                // اعتماد الترانزاكشن وحفظ كافة التعديلات والحركات العكسية دفعة واحدة
                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<bool>.Success(
                    true,
                    200,
                    $"تم إلغاء إذن التحويل المخزني ({transferOrder.TransferNumber}) وعكس أرصدته بنجاح.");
            }
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                return Result<bool>.Failure($"حدث خطأ داخلي أثناء إلغاء إذن التحويل المخزني: {ex.Message}", 500);
            }
        }
    }
}
