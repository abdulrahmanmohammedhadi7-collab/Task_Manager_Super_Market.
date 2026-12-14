using Application.Common.Models;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.Exceptions;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.PaymentBatches.Commands.CancelPaymentBatch
{
    public class CancelPaymentBatchCommandHandler : IRequestHandler<CancelPaymentBatchCommand, Result<bool>>
    {
        private readonly IGenericRepository<PaymentBatch> _batchRepo;
        private readonly IGenericRepository<CashTransaction> _cashRepo;
        private readonly IGenericRepository<PaymentAllocation> _allocationRepo;
        private readonly IGenericRepository<Order> _orderRepo;
        private readonly IGenericRepository<OrderReturn> _orderReturnRepo;
        private readonly IGenericRepository<PurchaseInvoice> _purchaseRepo;
        private readonly IGenericRepository<PurchaseReturn> _purchaseReturnRepo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;
        private readonly IUnitOfWork _unitOfWork;

        public CancelPaymentBatchCommandHandler(
            IGenericRepository<PaymentBatch> batchRepo,
            IGenericRepository<CashTransaction> cashRepo,
            IGenericRepository<PaymentAllocation> allocationRepo,
            IGenericRepository<Order> orderRepo,
            IGenericRepository<OrderReturn> orderReturnRepo,
            IGenericRepository<PurchaseInvoice> purchaseRepo,
            IGenericRepository<PurchaseReturn> purchaseReturnRepo,
            IDateTimeProvider dateTime,
            ICurrentUserService user,
            IUnitOfWork unitOfWork)
        {
            _batchRepo = batchRepo;
            _cashRepo = cashRepo;
            _allocationRepo = allocationRepo;
            _orderRepo = orderRepo;
            _orderReturnRepo = orderReturnRepo;
            _purchaseRepo = purchaseRepo;
            _purchaseReturnRepo = purchaseReturnRepo;
            _dateTime = dateTime;
            _user = user;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<bool>> Handle(CancelPaymentBatchCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var batch = await _batchRepo.GetTrackedAsync(b => b.PaymentBatchID == request.PaymentBatchId);
            if (batch == null)
                return Result<bool>.Failure("سند السداد المطلوب غير موجود.", 404);

            if (!batch.IsActive)
                return Result<bool>.Failure("سند السداد ملغى مسبقاً.", 409);

            // 1. منع إلغاء حزمة دفع تخص فاتورة بيع أو شراء مباشرة (تُلغى من CancelOrder / CancelPurchaseInvoice)
            bool isDirectInvoicePayment = await _cashRepo.AnyAsync(
                ct => ct.PaymentBatchId == batch.PaymentBatchID
                   && ct.IsActive
                   && (ct.OrderId.HasValue || ct.PurchaseInvoiceId.HasValue));

            if (isDirectInvoicePayment)
                return Result<bool>.Failure(
                    "هذا السند مرتبط بدفعة فورية داخل فاتورة مباشرة؛ لإلغائه يجب إلغاء الفاتورة نفسها.", 409);

            // 2. حماية الورديات المغلقة لدرج الكاشير الرئيسي (AccountId = 1)
            bool hasClosedDrawerTransaction = await _cashRepo.AnyAsync(
                ct => ct.PaymentBatchId == batch.PaymentBatchID
                   && ct.IsActive
                   && ct.AccountId == SystemAccountConsts.MainCashAccountId
                   && ct.Period != null
                   && ct.Period.IsClosed);

            if (hasClosedDrawerTransaction)
                return Result<bool>.Failure(
                    "لا يمكن إلغاء هذا السند لأن له حركة نقدية في درج الكاشير ضمن وردية مغلقة وجُردت بالفعل.", 409);

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                DateTime now = _dateTime.Now;

                // 🔒 قفل الوردية (إن وُجدت) + حزمة السداد + العميل/المورد (منع Double Cancel وتداخل FIFO)
                var lockKeys = new List<string> { LockKeys.PaymentBatchDocument(batch.PaymentBatchID) };
                if (batch.PeriodID.HasValue)
                    lockKeys.Add(LockKeys.Period(batch.PeriodID.Value));
                if (batch.CustomerID.HasValue)
                    lockKeys.Add(LockKeys.Customer(batch.CustomerID.Value));
                if (batch.SupplierId.HasValue)
                    lockKeys.Add(LockKeys.Supplier(batch.SupplierId.Value));

                await _unitOfWork.AcquireLocksAsync(lockKeys, cancellationToken);

                if (await _batchRepo.AnyAsync(b => b.PaymentBatchID == batch.PaymentBatchID && !b.IsActive))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure("سند السداد ملغى مسبقاً.", 409);
                }

                if (await _cashRepo.AnyAsync(
                    ct => ct.PaymentBatchId == batch.PaymentBatchID
                       && ct.IsActive
                       && ct.AccountId == SystemAccountConsts.MainCashAccountId
                       && ct.Period != null
                       && ct.Period.IsClosed))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure(
                        "لا يمكن إلغاء هذا السند لأن له حركة نقدية في درج الكاشير ضمن وردية مغلقة وجُردت بالفعل.", 409);
                }

                // 3. تعطيل حركات الصندوق التابعة للحزمة
                var transactions = await _cashRepo.GetListTrackedAsync(
                    ct => ct.PaymentBatchId == batch.PaymentBatchID && ct.IsActive);

                foreach (var ct in transactions)
                {
                    ct.IsActive = false;
                    ct.DeactivatedByUserId = userId;
                    ct.DeactivatedDate = now;
                    ct.LastModified = now;
                    ct.UserModified = userId;
                }

                // 4. تعطيل كل التخصيصات وحصر الفواتير المتأثرة لإعادة تقييم حالة دفعها
                var allocations = await _allocationRepo.GetListTrackedAsync(
                    a => a.PaymentBatchID == batch.PaymentBatchID && a.IsActive);

                var affectedOrderIds = allocations
                    .Where(a => a.OrderID.HasValue)
                    .Select(a => a.OrderID!.Value)
                    .Distinct()
                    .ToList();

                var affectedPurchaseIds = allocations
                    .Where(a => a.PurchaseInvoiceID.HasValue)
                    .Select(a => a.PurchaseInvoiceID!.Value)
                    .Distinct()
                    .ToList();

                foreach (var a in allocations)
                {
                    a.IsActive = false;
                    a.DeactivatedByUserID = userId;
                    a.DeactivatedDate = now;
                    a.LastModified = now;
                    a.UserModified = userId;
                }

                // 5. تعطيل رأس الحزمة وتوثيق السبب
                batch.IsActive = false;
                batch.DeactivatedByUserID = userId;
                batch.DeactivatedDate = now;
                batch.LastModified = now;
                batch.UserModified = userId;

                if (!string.IsNullOrWhiteSpace(request.Reason))
                {
                    string cancelNote = $"[إلغاء السند]: {request.Reason.Trim()}";
                    string combinedNotes = string.IsNullOrWhiteSpace(batch.Notes) ? cancelNote : $"{batch.Notes} | {cancelNote}";
                    batch.Notes = combinedNotes.Length > 1000 ? combinedNotes[..1000] : combinedNotes;
                }

                // 6. إعادة تقييم PaymentStatusId لكل فاتورة مبيعات متأثرة
                if (affectedOrderIds.Count > 0)
                {
                    var trackedOrders = await _orderRepo.GetListTrackedAsync(
                        o => affectedOrderIds.Contains(o.OrderId) && o.IsActive);

                    foreach (var order in trackedOrders)
                    {
                        var returns = await _orderReturnRepo.GetAllAsync(
                            selector: r => new { r.ReturnId, r.TotalRefundAmount },
                            predicate: r => r.OrderId == order.OrderId && r.IsActive);

                        decimal netOrder = Math.Max(0m, MoneyCalculator.RoundDecimal(
                            order.TotalAmountYer - returns.Sum(r => r.TotalRefundAmount)));

                        var remainingAllocs = await _allocationRepo.GetAllAsync(
                            selector: a => a.AllocatedAmount,
                            predicate: a => a.OrderID == order.OrderId
                                         && a.PaymentBatchID != batch.PaymentBatchID
                                         && a.IsActive
                                         && a.CashTransaction.IsActive
                                         && a.CashTransaction.IsIncome
                                         && a.CashTransaction.CashFlowDirection == CashFlowDirections.In
                                         && a.PaymentBatch.IsActive);

                        decimal grossPaid = MoneyCalculator.RoundDecimal(remainingAllocs.Sum());

                        decimal cashRefunded = 0m;
                        var retIds = returns.Select(r => r.ReturnId).ToList();
                        if (retIds.Count > 0)
                        {
                            var refunds = await _cashRepo.GetAllAsync(
                                selector: ct => ct.AmountYer,
                                predicate: ct => ct.IsActive && !ct.IsIncome && ct.CashFlowDirection == CashFlowDirections.Out
                                              && ct.TransactionType == TransactionTypes.Refund
                                              && ct.OrderReturnId.HasValue && retIds.Contains(ct.OrderReturnId.Value));
                            cashRefunded = MoneyCalculator.RoundDecimal(refunds.Sum());
                        }

                        decimal netPaid = MoneyCalculator.RoundDecimal(grossPaid - cashRefunded);
                        int newStatus = netPaid >= netOrder
                            ? PaymentStatusConsts.Paid
                            : netPaid > 0m ? PaymentStatusConsts.Partial : PaymentStatusConsts.Credit;

                        if (order.PaymentStatusId != newStatus)
                        {
                            order.PaymentStatusId = newStatus;
                            order.LastModified = now;
                            order.UserModified = userId;
                        }
                    }
                }

                // 7. إعادة تقييم PaymentStatusId لكل فاتورة مشتريات متأثرة
                if (affectedPurchaseIds.Count > 0)
                {
                    var trackedPurchases = await _purchaseRepo.GetListTrackedAsync(
                        p => affectedPurchaseIds.Contains(p.InvoiceId) && p.IsActive);

                    foreach (var inv in trackedPurchases)
                    {
                        var returns = await _purchaseReturnRepo.GetAllAsync(
                            selector: r => new { r.PurchaseReturnId, r.TotalCreditAmount },
                            predicate: r => r.PurchaseInvoiceId == inv.InvoiceId && r.IsActive);

                        decimal netInv = Math.Max(0m, MoneyCalculator.RoundDecimal(
                            inv.TotalAmount - returns.Sum(r => r.TotalCreditAmount)));

                        var remainingAllocs = await _allocationRepo.GetAllAsync(
                            selector: a => a.AllocatedAmount,
                            predicate: a => a.PurchaseInvoiceID == inv.InvoiceId
                                         && a.PaymentBatchID != batch.PaymentBatchID
                                         && a.IsActive
                                         && a.CashTransaction.IsActive
                                         && !a.CashTransaction.IsIncome
                                         && a.CashTransaction.CashFlowDirection == CashFlowDirections.Out
                                         && a.PaymentBatch.IsActive);

                        decimal grossPaid = MoneyCalculator.RoundDecimal(remainingAllocs.Sum());

                        decimal cashRefunded = 0m;
                        var retIds = returns.Select(r => r.PurchaseReturnId).ToList();
                        if (retIds.Count > 0)
                        {
                            var refunds = await _cashRepo.GetAllAsync(
                                selector: ct => ct.OriginalAmount,
                                predicate: ct => ct.IsActive && ct.IsIncome && ct.CashFlowDirection == CashFlowDirections.In
                                              && ct.PurchaseReturnId.HasValue && retIds.Contains(ct.PurchaseReturnId.Value));
                            cashRefunded = MoneyCalculator.RoundDecimal(refunds.Sum());
                        }

                        decimal netPaid = MoneyCalculator.RoundDecimal(grossPaid - cashRefunded);
                        int newStatus = netPaid >= netInv
                            ? PaymentStatusConsts.Paid
                            : netPaid > 0m ? PaymentStatusConsts.Partial : PaymentStatusConsts.Credit;

                        if (inv.PaymentStatusId != newStatus)
                        {
                            inv.PaymentStatusId = newStatus;
                            inv.LastModified = now;
                            inv.UserModified = userId;
                        }
                    }
                }

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<bool>.Success(true, 200, $"تم إلغاء سند السداد رقم ({batch.PaymentBatchID}) وعكس حركاته وتحديث الفواتير بنجاح.");
            }
            catch (ConcurrencyConflictException ex)
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                return Result<bool>.Failure(ex.Message, 409);
            }
            catch (Exception ex)
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                return Result<bool>.Failure($"حدث خطأ داخلي أثناء إلغاء سند السداد: {ex.Message}", 500);
            }
        }
    }
}
