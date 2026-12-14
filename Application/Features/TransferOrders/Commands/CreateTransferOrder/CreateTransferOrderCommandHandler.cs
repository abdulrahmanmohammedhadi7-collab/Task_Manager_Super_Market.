using Application.Common.Models;
using Application.Exceptions;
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
            // ✅ إصلاح 1: فحص صلاحية المستخدم والمدخلات الحرجة
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<string>.Failure("بيانات المستخدم غير صالحة.", 401);

            // 1. منع التكرار (Idempotency Check)
            var existingTransferNumber = await _transferRepo.GetAsync(
                predicate: t => t.IdempotencyKey == request.IdempotencyKey,
                selector: t => t.TransferNumber);

            if (existingTransferNumber != null)
            {
                return Result<string>.SuccessWithNote(existingTransferNumber, true, "تم تنفيذ إذن التحويل المخزني هذا مسبقاً.");
            }

            if (request.FromLocationId == request.ToLocationId)
                return Result<string>.Failure("لا يمكن التحويل من موقع إلى نفس الموقع.", 400);

            if (request.Items == null || request.Items.Count == 0)
                return Result<string>.Failure("يجب إضافة صنف واحد على الأقل للتحويل.", 400);

            // فحص فعالية الموقعين في استعلام واحد
            var locations = await _locationRepo.GetAllAsync(
                selector: l => new { l.LocationId, l.LocationName, l.IsActive },
                predicate: l => l.LocationId == request.FromLocationId || l.LocationId == request.ToLocationId);

            var fromLoc = locations.FirstOrDefault(l => l.LocationId == request.FromLocationId);
            var toLoc = locations.FirstOrDefault(l => l.LocationId == request.ToLocationId);

            if (fromLoc == null || !fromLoc.IsActive)
                return Result<string>.Failure("الموقع المرسِل غير موجود أو معطّل حالياً.", 400);

            if (toLoc == null || !toLoc.IsActive)
                return Result<string>.Failure("الموقع المستلِم غير موجود أو معطّل حالياً.", 400);

            // 2. جلب الوحدات، فحص فعاليتها، وجلب التكاليف الحالية
            var requestedUnitIds = request.Items.Select(i => i.UnitId).Distinct().ToList();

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

            if (unitsData.Count != requestedUnitIds.Count)
                return Result<string>.Failure("إحدى وحدات الأصناف المختارة غير موجودة.", 404);

            var unitsDict = unitsData.ToDictionary(u => u.UnitId);

            foreach (var reqItem in request.Items)
            {
                var u = unitsDict[reqItem.UnitId];
                if (!u.IsActive || !u.IsProductActive)
                    return Result<string>.Failure($"الصنف ({u.ProductName} - {u.UnitName}) معطّل حالياً ولا يمكن تحويله.", 400);

                if (u.PiecesPerUnit <= 0m)
                    return Result<string>.Failure($"معامل التحويل (PiecesPerUnit) للوحدة ({u.UnitName}) غير صالح.", 400);
            }

            var distinctProductIds = unitsData.Select(u => u.ProductId).Distinct().ToList();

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

            var costByUnitDict = currentPrices
                .Where(p => requestedUnitIds.Contains(p.UnitId))
                .GroupBy(p => p.UnitId)
                .ToDictionary(g => g.Key, g => g.First().EffectiveCost);

            var baseCostByProductDict = currentPrices
                .Where(p => p.PiecesPerUnit == 1m)
                .GroupBy(p => p.ProductId)
                .ToDictionary(g => g.Key, g => g.First().EffectiveCost);

            // 3. فتح الترانزاكشن وفحص كفاية الرصيد في الموقع المرسِل
            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                DateTime now = _dateTime.Now;

                // 🔒 قفل أصناف المخزون بترتيب حتمي (يمنع Lost Update و Deadlock التحويلات المتعاكسة A<->B)
                await _unitOfWork.AcquireLocksAsync(
                    distinctProductIds.Select(LockKeys.InventoryProduct),
                    cancellationToken);


                var balances = await _inventoryBalanceRepo.GetListTrackedAsync(
                    b => (b.LocationId == request.FromLocationId || b.LocationId == request.ToLocationId)
                      && distinctProductIds.Contains(b.ProductId));

                var fromBalancesDict = balances
                    .Where(b => b.LocationId == request.FromLocationId)
                    .ToDictionary(b => b.ProductId);

                var toBalancesDict = balances
                    .Where(b => b.LocationId == request.ToLocationId)
                    .ToDictionary(b => b.ProductId);

                // ✅ إصلاح 2: توحيد تقريب الفحص مع حلقة الخصم
                var requiredBaseQtyPerProduct = request.Items
                    .GroupBy(i => unitsDict[i.UnitId].ProductId)
                    .ToDictionary(
                        g => g.Key,
                        g => Math.Round(g.Sum(i => Math.Round(i.Quantity * unitsDict[i.UnitId].PiecesPerUnit, 3)), 3));

                foreach (var kvp in requiredBaseQtyPerProduct)
                {
                    int productId = kvp.Key;
                    decimal neededBaseQty = kvp.Value;

                    fromBalancesDict.TryGetValue(productId, out var fromBal);
                    decimal availableQty = fromBal?.Quantity ?? 0m;

                    if (availableQty < neededBaseQty)
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        var productName = unitsData.First(u => u.ProductId == productId).ProductName;
                        return Result<string>.Failure(
                            $"الرصيد المتاح للصنف ({productName}) في ({fromLoc.LocationName}) هو ({availableQty}) حبة، ولا يكفي لتحويل ({neededBaseQty}) حبة!", 400);
                    }
                }

                string transferNumber = await _sequenceGenerator.GetNextTransferNumberAsync(cancellationToken);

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
                    CreatedBy = userId,
                    LastModified = now,
                    UserModified = userId
                };

                // 4. بناء التفاصيل، تحديث الأرصدة، وتوثيق حركتي TransferOut و TransferIn
                foreach (var reqItem in request.Items)
                {
                    var unitInfo = unitsDict[reqItem.UnitId];
                    decimal baseQty = Math.Round(reqItem.Quantity * unitInfo.PiecesPerUnit, 3);

                    decimal unitCostSnapshot = 0m;
                    if (costByUnitDict.TryGetValue(reqItem.UnitId, out decimal directUnitCost) && directUnitCost > 0m)
                    {
                        unitCostSnapshot = MoneyCalculator.RoundDecimal(directUnitCost);
                    }
                    else if (baseCostByProductDict.TryGetValue(unitInfo.ProductId, out decimal baseUnitCost))
                    {
                        unitCostSnapshot = MoneyCalculator.RoundDecimal(baseUnitCost * unitInfo.PiecesPerUnit);
                    }

                    transferOrder.TransferDetails.Add(new TransferDetail
                    {
                        UnitId = reqItem.UnitId,
                        Quantity = reqItem.Quantity,
                        PiecesPerUnitSnapshot = unitInfo.PiecesPerUnit,
                        UnitCostSnapshot = unitCostSnapshot,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = userId,
                        LastModified = now,
                        UserModified = userId
                    });

                    var fromBalance = fromBalancesDict[unitInfo.ProductId];
                    fromBalance.Quantity = Math.Round(fromBalance.Quantity - baseQty, 3);
                    fromBalance.LastModified = now;
                    fromBalance.UserModified = userId;

                    await _inventoryLogRepo.AddAsync(new InventoryLog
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
                        CreatedBy = userId,
                        LastModified = now,
                        UserModified = userId
                    });

                    if (toBalancesDict.TryGetValue(unitInfo.ProductId, out var toBalance))
                    {
                        toBalance.Quantity = Math.Round(toBalance.Quantity + baseQty, 3);
                        toBalance.LastModified = now;
                        toBalance.UserModified = userId;
                    }
                    else
                    {
                        toBalance = new InventoryBalance
                        {
                            LocationId = request.ToLocationId,
                            ProductId = unitInfo.ProductId,
                            Quantity = baseQty,
                            CreatedAt = now,
                            CreatedBy = userId,
                            LastModified = now,
                            UserModified = userId
                        };
                        await _inventoryBalanceRepo.AddAsync(toBalance);
                        toBalancesDict[unitInfo.ProductId] = toBalance;
                    }

                    await _inventoryLogRepo.AddAsync(new InventoryLog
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
                        CreatedBy = userId,
                        LastModified = now,
                        UserModified = userId
                    });
                }

                await _transferRepo.AddAsync(transferOrder);
                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<string>.Success(
                    data: transferNumber,
                    statusCode: 201,
                    message: $"تم تنفيذ إذن التحويل المخزني ({transferNumber}) من ({fromLoc.LocationName}) إلى ({toLoc.LocationName}) بنجاح.");
            }

            catch (ConcurrencyConflictException ex)
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                return Result<string>.Failure(ex.Message, 409);
            }

            catch (Exception ex)
            {
                // ✅ إصلاح 3: حماية Rollback من إخفاء فحص التزامن أو الخطأ الأصلي
                try
                {
                    await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                }
                catch
                {
                    // تجاهل خطأ التراجع لاستكمال فحص التزامن
                }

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