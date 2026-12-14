using Application.Common.Models;
using Application.Exceptions;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.Orders.OrderReturns.Commands.CancelOrderReturn
{
    public class CancelOrderReturnCommandHandler : IRequestHandler<CancelOrderReturnCommand, Result<bool>>
    {
        private readonly IGenericRepository<OrderReturn> _returnRepo;
        private readonly IGenericRepository<OrderReturnItem> _returnItemRepo;
        private readonly IGenericRepository<Order> _orderRepo;
        private readonly IGenericRepository<OrderDetail> _orderDetailRepo;
        private readonly IGenericRepository<Period> _periodRepo;
        private readonly IGenericRepository<InventoryBalance> _inventoryBalanceRepo;
        private readonly IGenericRepository<InventoryLog> _inventoryLogRepo;
        private readonly IGenericRepository<CashTransaction> _cashRepo;
        private readonly IGenericRepository<PaymentAllocation> _allocationRepo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;
        private readonly IUnitOfWork _unitOfWork;

        public CancelOrderReturnCommandHandler(
            IGenericRepository<OrderReturn> returnRepo,
            IGenericRepository<OrderReturnItem> returnItemRepo,
            IGenericRepository<Order> orderRepo,
            IGenericRepository<OrderDetail> orderDetailRepo,
            IGenericRepository<Period> periodRepo,
            IGenericRepository<InventoryBalance> inventoryBalanceRepo,
            IGenericRepository<InventoryLog> inventoryLogRepo,
            IGenericRepository<CashTransaction> cashRepo,
            IGenericRepository<PaymentAllocation> allocationRepo,
            IDateTimeProvider dateTime,
            ICurrentUserService user,
            IUnitOfWork unitOfWork)
        {
            _returnRepo = returnRepo;
            _returnItemRepo = returnItemRepo;
            _orderRepo = orderRepo;
            _orderDetailRepo = orderDetailRepo;
            _periodRepo = periodRepo;
            _inventoryBalanceRepo = inventoryBalanceRepo;
            _inventoryLogRepo = inventoryLogRepo;
            _cashRepo = cashRepo;
            _allocationRepo = allocationRepo;
            _dateTime = dateTime;
            _user = user;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<bool>> Handle(CancelOrderReturnCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var orderReturn = await _returnRepo.GetTrackedAsync(r => r.ReturnId == request.ReturnId);
            if (orderReturn == null)
                return Result<bool>.Failure("إيصال مرتجع المبيعات المطلوب غير موجود.", 404);

            if (!orderReturn.IsActive)
                return Result<bool>.Failure("إيصال مرتجع المبيعات ملغى مسبقاً.", 409);

            // 1. فحص حالة الوردية (لا يُلغى مرتجع بعد إغلاق ورديته أو تعطيلها)
            var periodInfo = await _periodRepo.GetAsync(
                predicate: p => p.PeriodId == orderReturn.PeriodId,
                selector: p => new
                {
                    p.IsClosed,
                    p.IsActive,
                    LocationId = p.Register.LocationId,
                    IsLocationActive = p.Register.Location.IsActive
                });

            // ✅ إصلاح: فحص IsActive على الوردية أيضاً
            if (periodInfo == null || !periodInfo.IsActive)
                return Result<bool>.Failure("تعذّر العثور على الوردية المرتبطة بالمرتجع أو أنها معطّلة.", 400);

            if (periodInfo.IsClosed)
                return Result<bool>.Failure("لا يمكن إلغاء مرتجع مبيعات بعد إغلاق ورديته وجرد الصندوق.", 409);

            if (!periodInfo.IsLocationActive)
                return Result<bool>.Failure("لا يمكن إلغاء المرتجع لأن الفرع المرتبط به معطّل حالياً.", 400);

            var returnItems = await _returnItemRepo.GetListTrackedAsync(
                i => i.ReturnId == orderReturn.ReturnId && i.IsActive);

            if (returnItems.Count == 0)
                return Result<bool>.Failure("إيصال المرتجع لا يحتوي على أصناف فعالة لعكسها.", 400);

            var detailIds = returnItems.Select(i => i.OrderDetailId).Distinct().ToList();
            var detailsInfo = await _orderDetailRepo.GetAllAsync(
                selector: d => new
                {
                    d.OrderDetailId,
                    d.UnitId,
                    d.PiecesPerUnitSnapshot,
                    ProductId = d.Unit.ProductId,
                    ProductName = d.Unit.Product.Name
                },
                predicate: d => detailIds.Contains(d.OrderDetailId));

            var detailsDict = detailsInfo.ToDictionary(d => d.OrderDetailId);

            // ✅ إصلاح: التحقق من توفر جميع سطور الفاتورة الأصلية قبل الحساب وفتح الترانزاكشن
            var missingDetailIds = detailIds.Where(id => !detailsDict.ContainsKey(id)).ToList();
            if (missingDetailIds.Count > 0)
                return Result<bool>.Failure($"تعذّر العثور على بيانات سطور الفاتورة الأصلية: {string.Join(", ", missingDetailIds)}", 400);

            // حساب الكمية السليمة فقط التي أُعيدت للمعرض سابقاً (التالف لم يدخل المخزن أصلاً!)
            var goodBaseQtyToDeductPerProduct = returnItems
                .Select(ri => new
                {
                    Info = detailsDict[ri.OrderDetailId],
                    GoodBaseQty = Math.Round(Math.Max(0m, ri.QuantityReturned - ri.DamagedQuantity) * detailsDict[ri.OrderDetailId].PiecesPerUnitSnapshot, 3)
                })
                .Where(x => x.GoodBaseQty > 0m)
                .GroupBy(x => x.Info.ProductId)
                .ToDictionary(g => g.Key, g => Math.Round(g.Sum(x => x.GoodBaseQty), 3));

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                DateTime now = _dateTime.Now;
                var productIdsToDeduct = goodBaseQtyToDeductPerProduct.Keys.ToList();

                var lockKeys = productIdsToDeduct
                     .Select(LockKeys.InventoryProduct)
                     .Append(LockKeys.OrderDocument(orderReturn.OrderId))
                     .Append(LockKeys.Period(orderReturn.PeriodId));
                await _unitOfWork.AcquireLocksAsync(lockKeys, cancellationToken);

                if (await _periodRepo.AnyAsync(p => p.PeriodId == orderReturn.PeriodId && p.IsClosed))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure("لا يمكن إلغاء مرتجع مبيعات بعد إغلاق ورديته وجرد الصندوق.", 409);
                }
                // 🛡️ إعادة فحص عدم إلغاء المرتجع مسبقاً من SQL بعد القفل
                if (await _returnRepo.AnyAsync(r => r.ReturnId == orderReturn.ReturnId && !r.IsActive))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure("إيصال مرتجع المبيعات ملغى مسبقاً.", 409);
                }

                var balancesDict = new Dictionary<int, InventoryBalance>();
                if (productIdsToDeduct.Count > 0)
                {
                    var balances = await _inventoryBalanceRepo.GetListTrackedAsync(
                        b => b.LocationId == periodInfo.LocationId && productIdsToDeduct.Contains(b.ProductId));
                    balancesDict = balances.ToDictionary(b => b.ProductId);

                    // 2. فحص كفاية الرصيد في المعرض قبل سحب الكمية السليمة التي كانت قد أُعيدت
                    foreach (var kvp in goodBaseQtyToDeductPerProduct)
                    {
                        balancesDict.TryGetValue(kvp.Key, out var bal);
                        decimal available = bal?.Quantity ?? 0m;

                        if (available < kvp.Value)
                        {
                            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                            string prodName = detailsInfo.First(d => d.ProductId == kvp.Key).ProductName;
                            return Result<bool>.Failure(
                                $"لا يمكن إلغاء المرتجع لأن الصنف ({prodName}) قد أُعيد بيعه من المعرض (المتاح: {available} حبة، المطلوب سحبه: {kvp.Value} حبة).", 409);
                        }
                    }
                }

                // 3. سحب الكميات السليمة وتوثيق InventoryLogs العكسية وتعطيل سطور المرتجع
                foreach (var ri in returnItems)
                {
                    var dInfo = detailsDict[ri.OrderDetailId];
                    decimal goodBaseQty = Math.Round(Math.Max(0m, ri.QuantityReturned - ri.DamagedQuantity) * dInfo.PiecesPerUnitSnapshot, 3);

                    if (goodBaseQty > 0m)
                    {
                        var bal = balancesDict[dInfo.ProductId];
                        bal.Quantity = Math.Round(bal.Quantity - goodBaseQty, 3);
                        bal.LastModified = now;
                        bal.UserModified = userId;

                        await _inventoryLogRepo.AddAsync(new InventoryLog
                        {
                            UnitId = dInfo.UnitId,
                            ReturnId = orderReturn.ReturnId,
                            LocationId = periodInfo.LocationId,
                            ChangeQuantity = -goodBaseQty,
                            BalanceAfterChange = bal.Quantity,
                            ReasonTypeId = InventoryReasonConsts.ReturnOut,
                            LogDate = now,
                            IsActive = true,
                            CreatedAt = now,
                            CreatedBy = userId,
                            LastModified = now,
                            UserModified = userId
                        });
                    }

                    ri.IsActive = false;
                    ri.DeactivatedByUserId = userId;
                    ri.DeactivatedDate = now;
                    ri.LastModified = now;
                    ri.UserModified = userId;
                }

                // 4. تعطيل أي حركة صرف نقدي (REFUND OUT) مرتبطة بهذا المرتجع
                var linkedRefunds = await _cashRepo.GetListTrackedAsync(
                    ct => ct.OrderReturnId == orderReturn.ReturnId && ct.IsActive);

                foreach (var ct in linkedRefunds)
                {
                    ct.IsActive = false;
                    ct.DeactivatedByUserId = userId;
                    ct.DeactivatedDate = now;
                    ct.LastModified = now;
                    ct.UserModified = userId;
                }

                // 5. تعطيل رأس المرتجع وتوثيق السبب بأمان ضد تجاوز الطول الأقصى
                orderReturn.IsActive = false;
                orderReturn.DeactivatedByUserId = userId;
                orderReturn.DeactivatedDate = now;
                orderReturn.LastModified = now;
                orderReturn.UserModified = userId;

                if (!string.IsNullOrWhiteSpace(request.Reason))
                {
                    string cancelNote = $"[إلغاء المرتجع]: {request.Reason.Trim()}";
                    string combinedNotes = string.IsNullOrWhiteSpace(orderReturn.Notes)
                        ? cancelNote
                        : $"{orderReturn.Notes} | {cancelNote}";

                    // ✅ إصلاح: حماية ضد SQL Truncation
                    orderReturn.Notes = combinedNotes.Length > 1000 ? combinedNotes[..1000] : combinedNotes;
                }

                // 6. إعادة تقييم حالة دفع الفاتورة الأصلية (PaymentStatusId) بمطابقة View_CustomerOutstandingInvoices
                var originalOrder = await _orderRepo.GetTrackedAsync(o => o.OrderId == orderReturn.OrderId && o.IsActive);
                if (originalOrder != null)
                {
                    var otherActiveReturns = await _returnRepo.GetAllAsync(
                        selector: r => new { r.ReturnId, r.TotalRefundAmount },
                        predicate: r => r.OrderId == originalOrder.OrderId
                                     && r.ReturnId != orderReturn.ReturnId
                                     && r.IsActive);

                    decimal netOrderAfterCancel = Math.Max(0m, MoneyCalculator.RoundDecimal(
                        originalOrder.TotalAmountYer - otherActiveReturns.Sum(r => r.TotalRefundAmount)));

                    var activeAllocations = await _allocationRepo.GetAllAsync(
                        selector: a => a.AllocatedAmount,
                        predicate: a => a.OrderID == originalOrder.OrderId
                                     && a.IsActive
                                     && a.CashTransaction.IsActive
                                     && a.CashTransaction.IsIncome
                                     && a.CashTransaction.CashFlowDirection == CashFlowDirections.In
                                     && (a.CashTransaction.TransactionType == TransactionTypes.Receipt
                                         || a.CashTransaction.TransactionType == TransactionTypes.Sale)
                                     && a.PaymentBatch.IsActive == true);

                    decimal grossPaid = MoneyCalculator.RoundDecimal(activeAllocations.Sum());

                    decimal otherCashRefunds = 0m;
                    var otherReturnIds = otherActiveReturns.Select(r => r.ReturnId).ToList();
                    if (otherReturnIds.Count > 0)
                    {
                        var otherCash = await _cashRepo.GetAllAsync(
                            selector: ct => ct.AmountYer,
                            predicate: ct => ct.IsActive && !ct.IsIncome && ct.CashFlowDirection == CashFlowDirections.Out
                                          && ct.TransactionType == TransactionTypes.Refund
                                          && ct.OrderReturnId.HasValue && otherReturnIds.Contains(ct.OrderReturnId.Value));
                        otherCashRefunds = MoneyCalculator.RoundDecimal(otherCash.Sum());
                    }

                    decimal netPaid = MoneyCalculator.RoundDecimal(grossPaid - otherCashRefunds);

                    int newStatus = netPaid >= netOrderAfterCancel
                        ? PaymentStatusConsts.Paid
                        : (netPaid > 0m ? PaymentStatusConsts.Partial : PaymentStatusConsts.Credit);

                    if (originalOrder.PaymentStatusId != newStatus)
                    {
                        originalOrder.PaymentStatusId = newStatus;
                        originalOrder.LastModified = now;
                        originalOrder.UserModified = userId;
                    }
                }

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<bool>.Success(true, 200, $"تم إلغاء مرتجع المبيعات ({orderReturn.ReturnNumber}) وعكس أرصدته بنجاح.");
            }

            catch (ConcurrencyConflictException ex)
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                return Result<bool>.Failure(ex.Message, 409);
            }

            catch (Exception ex)
            {
                // ✅ إصلاح: حماية Rollback من إخفاء الخطأ الأصلي
                try
                {
                    await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                }
                catch
                {
                    // تجاهل خطأ التراجع لإظهار الخطأ الأصلي
                }

                return Result<bool>.Failure($"حدث خطأ داخلي أثناء إلغاء مرتجع المبيعات: {ex.Message}", 500);
            }
        }
    }
}