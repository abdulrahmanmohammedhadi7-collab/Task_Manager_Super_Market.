using Application.Common.Models;
using Application.Exceptions;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.CashTransactions.Commands.CancelCashTransaction
{

    public class CancelCashTransactionCommandHandler : IRequestHandler<CancelCashTransactionCommand, Result<bool>>
    {
        private readonly IGenericRepository<CashTransaction> _cashRepo;
        private readonly IGenericRepository<Period> _periodRepo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;
        private readonly IUnitOfWork _unitOfWork;

        public CancelCashTransactionCommandHandler(
            IGenericRepository<CashTransaction> cashRepo,
            IGenericRepository<Period> periodRepo,
            IDateTimeProvider dateTime,
            ICurrentUserService user,
            IUnitOfWork unitOfWork)
        {
            _cashRepo = cashRepo;
            _periodRepo = periodRepo;
            _dateTime = dateTime;
            _user = user;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<bool>> Handle(CancelCashTransactionCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var tx = await _cashRepo.GetTrackedAsync(c => c.TransactionId == request.TransactionId);
            if (tx == null)
                return Result<bool>.Failure("الحركة المالية المطلوبة غير موجودة.", 404);

            if (!tx.IsActive)
                return Result<bool>.Failure("الحركة المالية ملغاة مسبقاً.", 409);

            // 1. منع إلغاء أي حركة مرتبطة بفاتورة أو مرتجع أو حزمة سداد (تُلغى من عملياتها الخاصة فقط!)
            if (tx.PaymentBatchId.HasValue || tx.OrderId.HasValue || tx.OrderReturnId.HasValue
                || tx.PurchaseInvoiceId.HasValue || tx.PurchaseReturnId.HasValue
                || tx.CustomerId.HasValue || tx.SupplierId.HasValue)
            {
                return Result<bool>.Failure(
                    "لا يمكن إلغاء هذه الحركة من هنا لأنها مرتبطة بفاتورة أو مرتجع أو سند سداد؛ يجب إلغاء المستند الأصلي نفسه.", 409);
            }

            // جلب طرفي الحركة لو كانت تحويلاً مالياً (TransferGroupId) لتعطيلهما معاً
            var targetsToCancel = tx.TransferGroupId.HasValue
                ? await _cashRepo.GetListTrackedAsync(c => c.TransferGroupId == tx.TransferGroupId && c.IsActive)
                : new List<CashTransaction> { tx };

            // 2. حماية الورديات المغلقة إذا مست أي حركة درج الكاشير الرئيسي (1)
            var drawerPeriodIds = targetsToCancel
                .Where(c => c.AccountId == SystemAccountConsts.MainCashAccountId && c.PeriodId.HasValue)
                .Select(c => c.PeriodId!.Value)
                .Distinct()
                .ToList();

            if (drawerPeriodIds.Count > 0)
            {
                bool anyClosed = await _periodRepo.AnyAsync(p => drawerPeriodIds.Contains(p.PeriodId) && p.IsClosed);
                if (anyClosed)
                    return Result<bool>.Failure("لا يمكن إلغاء حركة مالية مسجلة في درج الكاشير ضمن وردية مغلقة وجُردت بالفعل.", 409);
            }

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                // 🔒 قفل المستند + الحسابات المتأثرة + الورديات المتأثرة (لمنع Double Cancel أو تداخل إغلاق الوردية)
                var lockKeys = targetsToCancel
                    .Select(c => LockKeys.FinancialAccount(c.AccountId))
                    .Concat(drawerPeriodIds.Select(LockKeys.Period))
                    .Append(LockKeys.CashTransactionDocument(tx.TransactionId));

                await _unitOfWork.AcquireLocksAsync(lockKeys, cancellationToken);

                if (await _cashRepo.AnyAsync(c => c.TransactionId == tx.TransactionId && !c.IsActive))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure("الحركة المالية ملغاة مسبقاً.", 409);
                }

                if (drawerPeriodIds.Count > 0 && await _periodRepo.AnyAsync(p => drawerPeriodIds.Contains(p.PeriodId) && p.IsClosed))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure("لا يمكن إلغاء حركة مالية مسجلة في درج الكاشير ضمن وردية مغلقة وجُردت بالفعل.", 409);
                }

                DateTime now = _dateTime.Now;
                string? cancelNote = string.IsNullOrWhiteSpace(request.Reason) ? null : $"[إلغاء]: {request.Reason.Trim()}";

                foreach (var item in targetsToCancel)
                {
                    item.IsActive = false;
                    item.DeactivatedByUserId = userId;
                    item.DeactivatedDate = now;
                    item.LastModified = now;
                    item.UserModified = userId;

                    if (cancelNote != null)
                    {
                        string combined = string.IsNullOrWhiteSpace(item.Notes) ? cancelNote : $"{item.Notes} | {cancelNote}";
                        item.Notes = combined.Length > 1000 ? combined[..1000] : combined;
                    }
                }

                await _unitOfWork.SaveChangesAsync(cancellationToken);
                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                string msg = tx.TransferGroupId.HasValue
                    ? "تم إلغاء قيد التحويل المالي (الطرفين معاً) بنجاح."
                    : "تم إلغاء الحركة المالية بنجاح.";

                return Result<bool>.Success(true, 200, msg);
            }
            catch (ConcurrencyConflictException ex)
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                return Result<bool>.Failure(ex.Message, 409);
            }
            catch
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                throw;
            }
        }
        }
}
