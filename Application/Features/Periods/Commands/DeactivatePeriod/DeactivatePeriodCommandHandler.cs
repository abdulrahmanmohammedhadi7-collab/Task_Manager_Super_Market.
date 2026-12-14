using Application.Common.Models;
using Application.Exceptions;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using MediatR;

namespace Application.Features.Periods.Commands.DeactivatePeriod
{
    public class DeactivatePeriodCommandHandler : IRequestHandler<DeactivatePeriodCommand, Result<bool>>
    {
        private readonly IPeriodRepository _periodRepo;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;
        private readonly IUnitOfWork _unitOfWork;

        public DeactivatePeriodCommandHandler(
            IPeriodRepository periodRepo,
            ICurrentUserService user,
            IDateTimeProvider dateTime,
            IUnitOfWork unitOfWork)
        {
            _periodRepo = periodRepo;
            _user = user;
            _dateTime = dateTime;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<bool>> Handle(DeactivatePeriodCommand request, CancellationToken cancellationToken)
        {
            // ✅ إصلاح: فحص صلاحية معرف المستخدم قبل التعديل
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            // 1. جلب الوردية متتبعة للتعديل
            var period = await _periodRepo.GetTrackedAsync(p => p.PeriodId == request.PeriodId);

            if (period == null)
                return Result<bool>.Failure("الوردية المطلوبة غير موجودة.", 404);

            if (!period.IsActive)
                return Result<bool>.Failure("هذه الوردية معطلة مسبقاً.", 409);

            if (period.IsClosed)
                return Result<bool>.Failure("لا يمكن تعطيل وردية مغلقة؛ الورديات المغلقة تُحفظ للسجلات المحاسبية.", 409);

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                // 🔒 قفل الوردية لمنع تعطيلها بالتزامن مع تسجيل فاتورة أو إغلاق عليها
                await _unitOfWork.AcquireLocksAsync(
                    new[] { LockKeys.Period(period.PeriodId) },
                    cancellationToken);

                if (await _periodRepo.AnyAsync(p => p.PeriodId == period.PeriodId && !p.IsActive))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure("هذه الوردية معطلة مسبقاً.", 409);
                }

                if (await _periodRepo.AnyAsync(p => p.PeriodId == period.PeriodId && p.IsClosed))
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure("لا يمكن تعطيل وردية مغلقة؛ الورديات المغلقة تُحفظ للسجلات المحاسبية.", 409);
                }

                // 2. فحص الجداول المرتبطة بالوردية بعد أخذ القفل
                string? linkedConflictReason = await _periodRepo.GetLinkedRecordsConflictReasonAsync(period.PeriodId, cancellationToken);

                if (linkedConflictReason != null)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<bool>.Failure(
                        $"لا يمكن تعطيل الوردية لوجود {linkedConflictReason} مرتبطة بها. يجب إغلاقها نظامياً بدلاً من تعطيلها.", 409);
                }

                // 3. تطبيق التعطيل المنطقي المطابق لقيد CK_Periods_Deactivation
                DateTime now = _dateTime.Now;

                period.IsActive = false;
                period.DeactivatedByUserId = userId;
                period.DeactivatedDate = now;
                period.LastModified = now;
                period.UserModified = userId;

                await _periodRepo.SaveChangesAsync();
                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                return Result<bool>.Success(true, 200, "تم تعطيل الوردية الفارغة بنجاح وتحرير جهاز الكاشير.");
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