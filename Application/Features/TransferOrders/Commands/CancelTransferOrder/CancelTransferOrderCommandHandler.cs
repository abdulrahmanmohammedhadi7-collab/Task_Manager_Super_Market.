using Application.Common.Models;
using Application.Exceptions;
using Application.Interfaces.Models;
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
            IUnitOfWork unitOfWork,
            IDateTimeProvider dateTime)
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
            // ✅ إصلاح 1: فحص صلاحية المستخدم
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            // 1. جلب إذن التحويل وفحص حالته وحالة الموقعين
            var transferOrder = await _transferRepo.GetTrackedAsync(t => t.TransferId == request.TransferId);
            if (transferOrder == null)
                return Result<bool>.Failure("إذن التحويل المخزني المطلوب غير موجود.", 404);

            if (transferOrder.IsActive != true)
                return Result<bool>.Failure("إذن التحويل المخزني ملغى مسبقاً.", 409);

            var locations = await _locationRepo.GetAllAsync(
                selector: l => new { l.LocationId, l.LocationName, l.IsActive },
                predicate: l => l.LocationId == transferOrder.FromLocationId || l.LocationId == transferOrder.ToLocationId);

            var fromLoc = locations.FirstOrDefault(l => l.LocationId == transferOrder.FromLocationId);
            var toLoc = locations.FirstOrDefault(l => l.LocationId == transferOrder.ToLocationId);

            if (fromLoc == null || !fromLoc.IsActive || toLoc == null || !toLoc.IsActive)
                return Result<bool>.Failure("لا يمكن إلغاء إذن التحويل لأن أحد الموقعين المرتبطين به معطّل حالياً.", 400);

            // 2. جلب تفاصيل التحويل وربطها بالمنتجات
            var details = await _transferDetailRepo.GetListTrackedAsync(
                td => td.TransferId == transferOrder.TransferId && td.IsActive);

            if (details.Count == 0)
                return Result<bool>.Failure("إذن التحويل لا يحتوي على تفاصيل فعالة لعكسها.", 400);

            var unitIds = details.Select(d => d.UnitId).Distinct().ToList();
            var unitsInfo = await _unitRepo.GetAllAsync(
                selector: u => new { u.UnitId, u.ProductId, ProductName = u.Product.Name },
                predicate: u => unitIds.Contains(u.UnitId));

            var unitsDict = unitsInfo.ToDictionary(u => u.UnitId);

            var missingUnitIds = unitIds.Except(unitsDict.Keys).ToList();
            if (missingUnitIds.Count > 0)
                return Result<bool>.Failure("تعذر العثور على بعض الوحدات المرتبطة بتفاصيل التحويل.", 409);

            // ✅ إصلاح 2: توحيد تقريب الفحص مع حلقة العكس
            var baseQtyToReversePerProduct = details
                .GroupBy(d => unitsDict[d.UnitId].ProductId)
                .ToDictionary(
                    g => g.Key,
                    g => Math.Round(g.Sum(d => Math.Round(d.Quantity * d.PiecesPerUnitSnapshot, 3)), 3));

            var distinctProductIds = baseQtyToReversePerProduct.Keys.ToList();

            // 3. فتح الترانزاكشن وفحص كفاية الرصيد في الموقع المستلم قبل العكس
            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                DateTime now = _dateTime.Now;

                // 🔒 قفل إذن التحويل وأصناف المخزون بترتيب هرمي موحّد (02:DOC ثم 05:INV)
                var lockKeys = distinctProductIds
                    .Select(LockKeys.InventoryProduct)
                    .Append(LockKeys.TransferDocument(transferOrder.TransferId));
                await _unitOfWork.AcquireLocksAsync(lockKeys, cancellationToken);

                // 🛡️ إعادة فحص حالة الإذن مباشرة من SQL بعد القفل (منع Double Cancel)
                if (await _transferRepo.AnyAsync(t => t.TransferId == transferOrder.TransferId && t.IsActive != true))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure("إذن التحويل المخزني ملغى مسبقاً.", 409);
                }


                var balances = await _inventoryBalanceRepo.GetListTrackedAsync(
                    b => (b.LocationId == transferOrder.FromLocationId || b.LocationId == transferOrder.ToLocationId)
                      && distinctProductIds.Contains(b.ProductId));

                var fromBalancesDict = balances
                    .Where(b => b.LocationId == transferOrder.FromLocationId)
                    .ToDictionary(b => b.ProductId);

                var toBalancesDict = balances
                    .Where(b => b.LocationId == transferOrder.ToLocationId)
                    .ToDictionary(b => b.ProductId);

                foreach (var kvp in baseQtyToReversePerProduct)
                {
                    int productId = kvp.Key;
                    decimal neededToReverseQty = kvp.Value;

                    toBalancesDict.TryGetValue(productId, out var toBal);
                    decimal availableInToLocation = toBal?.Quantity ?? 0m;

                    if (availableInToLocation < neededToReverseQty)
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        string productName = unitsInfo.First(u => u.ProductId == productId).ProductName;
                        return Result<bool>.Failure(
                            $"لا يمكن إلغاء إذن التحويل لأن الصنف ({productName}) في ({toLoc.LocationName}) قد تم التصرف بجزء منه أو بيعه (الرصيد المتاح: {availableInToLocation} حبة، المطلوب إرجاعه: {neededToReverseQty} حبة).", 409);
                    }
                }

                // 4. عكس الأرصدة وتوثيق InventoryLogs وتعطيل السطور ورأس الإذن
                foreach (var detail in details)
                {
                    var unitInfo = unitsDict[detail.UnitId];
                    decimal baseQty = Math.Round(detail.Quantity * detail.PiecesPerUnitSnapshot, 3);

                    var toBalance = toBalancesDict[unitInfo.ProductId];
                    toBalance.Quantity = Math.Round(toBalance.Quantity - baseQty, 3);
                    toBalance.LastModified = now;
                    toBalance.UserModified = userId;

                    await _inventoryLogRepo.AddAsync(new InventoryLog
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
                        CreatedBy = userId,
                        LastModified = now,
                        UserModified = userId
                    });

                    if (fromBalancesDict.TryGetValue(unitInfo.ProductId, out var fromBalance))
                    {
                        fromBalance.Quantity = Math.Round(fromBalance.Quantity + baseQty, 3);
                        fromBalance.LastModified = now;
                        fromBalance.UserModified = userId;
                    }
                    else
                    {
                        fromBalance = new InventoryBalance
                        {
                            LocationId = transferOrder.FromLocationId,
                            ProductId = unitInfo.ProductId,
                            Quantity = baseQty,
                            CreatedAt = now,
                            CreatedBy = userId,
                            LastModified = now,
                            UserModified = userId
                        };
                        await _inventoryBalanceRepo.AddAsync(fromBalance);
                        fromBalancesDict[unitInfo.ProductId] = fromBalance;
                    }

                    await _inventoryLogRepo.AddAsync(new InventoryLog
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
                        CreatedBy = userId,
                        LastModified = now,
                        UserModified = userId
                    });

                    detail.IsActive = false;
                    detail.DeactivatedByUserId = userId;
                    detail.DeactivatedDate = now;
                    detail.LastModified = now;
                    detail.UserModified = userId;
                }

                transferOrder.IsActive = false;
                transferOrder.DeactivatedByUserId = userId;
                transferOrder.DeactivatedDate = now;
                transferOrder.LastModified = now;
                transferOrder.UserModified = userId;

                if (!string.IsNullOrWhiteSpace(request.Reason))
                {
                    string cancelNote = $"[إلغاء التحويل]: {request.Reason.Trim()}";
                    string combinedNotes = string.IsNullOrWhiteSpace(transferOrder.Notes)
                        ? cancelNote
                        : $"{transferOrder.Notes} | {cancelNote}";

                    // ✅ إصلاح 3: حماية ضد SQL Truncation
                    transferOrder.Notes = combinedNotes.Length > 1000 ? combinedNotes[..1000] : combinedNotes;
                }

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<bool>.Success(true,200,$"تم إلغاء إذن التحويل المخزني ({transferOrder.TransferNumber}) وعكس أرصدته بنجاح.");
            }

            catch (ConcurrencyConflictException ex)
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                return Result<bool>.Failure(ex.Message, 409);
            }

            catch (Exception ex)
            {
                // ✅ إصلاح 4: حماية التراجع
                try
                {
                    await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                }
                catch
                {
                    // تجاهل خطأ التراجع لإظهار الخطأ الأصلي
                }

                return Result<bool>.Failure($"حدث خطأ داخلي أثناء إلغاء إذن التحويل المخزني: {ex.Message}", 500);
            }
        }
    }
}