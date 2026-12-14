using Application.Common.Models;
using Application.Exceptions;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.Orders.Commands.CancelOrder
{
    public class CancelOrderCommandHandler : IRequestHandler<CancelOrderCommand, Result<bool>>
    {
        private readonly IGenericRepository<Order> _orderRepo;
        private readonly IGenericRepository<OrderDetail> _orderDetailRepo;
        private readonly IGenericRepository<OrderReturn> _orderReturnRepo;
        private readonly IGenericRepository<Period> _periodRepo;
        private readonly IGenericRepository<ProductUnit> _unitRepo;
        private readonly IGenericRepository<InventoryBalance> _inventoryBalanceRepo;
        private readonly IGenericRepository<InventoryLog> _inventoryLogRepo;
        private readonly IGenericRepository<PaymentAllocation> _allocationRepo;
        private readonly IGenericRepository<CashTransaction> _cashRepo;
        private readonly IGenericRepository<PaymentBatch> _batchRepo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;
        private readonly IUnitOfWork _unitOfWork;

        public CancelOrderCommandHandler(
            IGenericRepository<Order> orderRepo,
            IGenericRepository<OrderDetail> orderDetailRepo,
            IGenericRepository<OrderReturn> orderReturnRepo,
            IGenericRepository<Period> periodRepo,
            IGenericRepository<ProductUnit> unitRepo,
            IGenericRepository<InventoryBalance> inventoryBalanceRepo,
            IGenericRepository<InventoryLog> inventoryLogRepo,
            IGenericRepository<PaymentAllocation> allocationRepo,
            IGenericRepository<CashTransaction> cashRepo,
            IGenericRepository<PaymentBatch> batchRepo,
            IDateTimeProvider dateTime,
            ICurrentUserService user,
            IUnitOfWork unitOfWork)
        {
            _orderRepo = orderRepo;
            _orderDetailRepo = orderDetailRepo;
            _orderReturnRepo = orderReturnRepo;
            _periodRepo = periodRepo;
            _unitRepo = unitRepo;
            _inventoryBalanceRepo = inventoryBalanceRepo;
            _inventoryLogRepo = inventoryLogRepo;
            _allocationRepo = allocationRepo;
            _cashRepo = cashRepo;
            _batchRepo = batchRepo;
            _dateTime = dateTime;
            _user = user;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<bool>> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var order = await _orderRepo.GetTrackedAsync(o => o.OrderId == request.OrderId);
            if (order == null)
                return Result<bool>.Failure("فاتورة المبيعات المطلوبة غير موجودة.", 404);

            if (!order.IsActive)
                return Result<bool>.Failure("فاتورة المبيعات ملغاة مسبقاً.", 409);

            // 1. فحص حالة الوردية والفرع (يُمنع إلغاء فاتورة بعد إغلاق ورديتها أو تعطيلها)
            var periodInfo = await _periodRepo.GetAsync(
                predicate: p => p.PeriodId == order.PeriodId,
                selector: p => new
                {
                    p.IsClosed,
                    p.IsActive,
                    LocationId = p.Register.LocationId,
                    IsLocationActive = p.Register.Location.IsActive
                });

            // ✅ إصلاح: فحص IsActive على الوردية أيضاً
            if (periodInfo == null || !periodInfo.IsActive)
                return Result<bool>.Failure("تعذّر العثور على بيانات الوردية المرتبطة بالفاتورة أو أنها معطّلة.", 400);

            if (periodInfo.IsClosed)
                return Result<bool>.Failure("لا يمكن إلغاء فاتورة مبيعات بعد إغلاق ورديتها وجرد الصندوق؛ استخدم مرتجع المبيعات بدلاً من الإلغاء.", 409);

            if (!periodInfo.IsLocationActive)
                return Result<bool>.Failure("لا يمكن إلغاء الفاتورة لأن الفرع المرتبط بها معطّل حالياً.", 400);

            // 2. منع الإلغاء إذا وُجدت مرتجعات مبيعات فعالة مرتبطة بهذه الفاتورة
            bool hasActiveReturns = await _orderReturnRepo.AnyAsync(r => r.OrderId == order.OrderId && r.IsActive);
            if (hasActiveReturns)
                return Result<bool>.Failure("لا يمكن إلغاء فاتورة المبيعات لوجود مرتجعات مبيعات فعالة مرتبطة بها؛ ألغِ المرتجعات أولاً.", 409);

            // 3. منع الإلغاء إذا سُدّدت عليها سندات قبض لاحقة غير الدفع الفوري وقت البيع
            bool hasSubsequentReceipts = await _allocationRepo.AnyAsync(
                a => a.OrderID == order.OrderId
                  && a.IsActive
                  && a.CashTransaction.IsActive
                  && a.CashTransaction.OrderId != order.OrderId);

            if (hasSubsequentReceipts)
                return Result<bool>.Failure("لا يمكن إلغاء الفاتورة لوجود سندات قبض لاحقة مخصصة لها؛ ألغِ سندات القبض أولاً.", 409);

            var details = await _orderDetailRepo.GetListTrackedAsync(d => d.OrderId == order.OrderId && d.IsActive);
            if (details.Count == 0)
                return Result<bool>.Failure("فاتورة المبيعات لا تحتوي على أصناف فعالة لعكسها.", 400);

            var unitIds = details.Select(d => d.UnitId).Distinct().ToList();
            var unitsDict = (await _unitRepo.GetAllAsync(
                selector: u => new { u.UnitId, u.ProductId },
                predicate: u => unitIds.Contains(u.UnitId)))
                .ToDictionary(u => u.UnitId, u => u.ProductId);

            // ✅ إصلاح: حماية ضد نقص أي وحدة في unitsDict قبل فتح الترانزاكشن
            var missingUnitIds = unitIds.Where(id => !unitsDict.ContainsKey(id)).ToList();
            if (missingUnitIds.Count > 0)
                return Result<bool>.Failure($"تعذّر العثور على بيانات وحدات الأصناف التالية: {string.Join(", ", missingUnitIds)}", 400);

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                DateTime now = _dateTime.Now;
                var productIds = unitsDict.Values.Distinct().ToList();

                var lockKeys = productIds
                     .Select(LockKeys.InventoryProduct)
                     .Append(LockKeys.OrderDocument(order.OrderId))
                     .Append(LockKeys.Period(order.PeriodId));
                await _unitOfWork.AcquireLocksAsync(lockKeys, cancellationToken);

                if (await _periodRepo.AnyAsync(p => p.PeriodId == order.PeriodId && p.IsClosed))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure("لا يمكن إلغاء فاتورة مبيعات بعد إغلاق ورديتها وجرد الصندوق؛ استخدم مرتجع المبيعات بدلاً من الإلغاء.", 409);
                }

                // 🛡️ إعادة فحص الحالة مباشرة من SQL بعد أخذ القفل (منع Double Cancel أو تداخل مرتجع/سداد)
                if (await _orderRepo.AnyAsync(o => o.OrderId == order.OrderId && !o.IsActive))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure("فاتورة المبيعات ملغاة مسبقاً.", 409);
                }

                if (await _orderReturnRepo.AnyAsync(r => r.OrderId == order.OrderId && r.IsActive))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure("لا يمكن إلغاء فاتورة المبيعات لوجود مرتجعات مبيعات فعالة مرتبطة بها؛ ألغِ المرتجعات أولاً.", 409);
                }

                if (await _allocationRepo.AnyAsync(
                    a => a.OrderID == order.OrderId
                      && a.IsActive
                      && a.CashTransaction.IsActive
                      && a.CashTransaction.OrderId != order.OrderId))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure("لا يمكن إلغاء الفاتورة لوجود سندات قبض لاحقة مخصصة لها؛ ألغِ سندات القبض أولاً.", 409);
                }

                var balances = await _inventoryBalanceRepo.GetListTrackedAsync(
                    b => b.LocationId == periodInfo.LocationId && productIds.Contains(b.ProductId));
                var balancesDict = balances.ToDictionary(b => b.ProductId);

                // 4. إعادة الكميات المباعة إلى رصيد الفرع وتوثيق قيود دخول عكسية في InventoryLogs
                foreach (var detail in details)
                {
                    int productId = unitsDict[detail.UnitId];
                    decimal baseQty = Math.Round(detail.Quantity * detail.PiecesPerUnitSnapshot, 3);

                    if (balancesDict.TryGetValue(productId, out var bal))
                    {
                        bal.Quantity = Math.Round(bal.Quantity + baseQty, 3);
                        bal.LastModified = now;
                        bal.UserModified = userId;
                    }
                    else
                    {
                        bal = new InventoryBalance
                        {
                            LocationId = periodInfo.LocationId,
                            ProductId = productId,
                            Quantity = baseQty,
                            CreatedAt = now,
                            CreatedBy = userId,
                            LastModified = now,
                            UserModified = userId
                        };
                        await _inventoryBalanceRepo.AddAsync(bal);
                        balancesDict[productId] = bal;
                    }

                    await _inventoryLogRepo.AddAsync(new InventoryLog
                    {
                        UnitId = detail.UnitId,
                        OrderId = order.OrderId,
                        LocationId = periodInfo.LocationId,
                        ChangeQuantity = baseQty,
                        BalanceAfterChange = bal.Quantity,
                        ReasonTypeId = InventoryReasonConsts.ReturnIn,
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

                // 5. تعطيل التخصيصات وحركات الصندوق الفورية (بما فيها الباقي CHANGE) وحزمة الدفع
                var immediateAllocations = await _allocationRepo.GetListTrackedAsync(
                    a => a.OrderID == order.OrderId && a.IsActive);

                foreach (var a in immediateAllocations)
                {
                    a.IsActive = false;
                    a.DeactivatedByUserID = userId;
                    a.DeactivatedDate = now;
                    a.LastModified = now;
                    a.UserModified = userId;
                }

                var immediateCashTransactions = await _cashRepo.GetListTrackedAsync(
                    ct => ct.OrderId == order.OrderId && ct.IsActive);

                var batchIds = immediateCashTransactions
                    .Where(ct => ct.PaymentBatchId.HasValue)
                    .Select(ct => ct.PaymentBatchId!.Value)
                    .Distinct()
                    .ToList();

                foreach (var ct in immediateCashTransactions)
                {
                    ct.IsActive = false;
                    ct.DeactivatedByUserId = userId;
                    ct.DeactivatedDate = now;
                    ct.LastModified = now;
                    ct.UserModified = userId;
                }

                if (batchIds.Count > 0)
                {
                    var batches = await _batchRepo.GetListTrackedAsync(
                        pb => batchIds.Contains(pb.PaymentBatchID) && pb.IsActive == true);

                    foreach (var pb in batches)
                    {
                        pb.IsActive = false;
                        pb.DeactivatedByUserID = userId;
                        pb.DeactivatedDate = now;
                        pb.LastModified = now;
                        pb.UserModified = userId;
                    }
                }

                // 6. تعطيل رأس الفاتورة وتوثيق السبب بأمان ضد تجاوز الطول الأقصى للعمود (1000 حرف)
                order.IsActive = false;
                order.DeactivatedByUserId = userId;
                order.DeactivatedDate = now;
                order.LastModified = now;
                order.UserModified = userId;

                if (!string.IsNullOrWhiteSpace(request.Reason))
                {
                    string cancelNote = $"[إلغاء فاتورة المبيعات]: {request.Reason.Trim()}";
                    string combinedNotes = string.IsNullOrWhiteSpace(order.Notes)
                        ? cancelNote
                        : $"{order.Notes} | {cancelNote}";

                    // ✅ إصلاح: حماية ضد خطأ SQL Truncation إذا تجاوزت الملاحظات 1000 حرف
                    order.Notes = combinedNotes.Length > 1000 ? combinedNotes[..1000] : combinedNotes;
                }

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<bool>.Success(true, 200, $"تم إلغاء فاتورة المبيعات ({order.ReceiptNumber}) وإعادة المخزون وعكس حركاتها المالية بنجاح.");
            }

            catch (ConcurrencyConflictException ex)
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                return Result<bool>.Failure(ex.Message, 409);
            }

            catch (Exception ex)
            {
                // ✅ إصلاح: حماية التراجع من إخفاء الخطأ الأصلي
                try
                {
                    await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                }
                catch
                {
                    // تجاهل خطأ التراجع لإظهار الخطأ الأصلي
                }

                return Result<bool>.Failure($"حدث خطأ داخلي أثناء إلغاء فاتورة المبيعات: {ex.Message}", 500);
            }
        }
    }
}