

using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using MediatR;

namespace Application.Features.Periods.Commands.DeactivatePeriod
{
    public class DeactivatePeriodCommandHandler : IRequestHandler<DeactivatePeriodCommand, Result<bool>>
    {
        private readonly IPeriodRepository _periodRepo;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;


        public DeactivatePeriodCommandHandler(
            IPeriodRepository periodRepo,
            ICurrentUserService user,IDateTimeProvider dateTime)
        {
            _periodRepo = periodRepo;
            _user = user;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(DeactivatePeriodCommand request, CancellationToken cancellationToken)
        {

            // 1. جلب الوردية متتبعة للتعديل
            var period = await _periodRepo.GetTrackedAsync(p => p.PeriodId == request.PeriodId);

            if (period == null)
                return Result<bool>.Failure("الوردية المطلوبة غير موجودة.", 404);

            if (!period.IsActive)
                return Result<bool>.Failure("هذه الوردية معطلة مسبقاً.", 409);

            if (period.IsClosed)
                return Result<bool>.Failure("لا يمكن تعطيل وردية مغلقة؛ الورديات المغلقة تُحفظ للسجلات المحاسبية.", 409);

            // 3. فحص الجداول الـ 7 المرتبطة بالوردية (منع التعطيل إذا عليها أي حركة)
            string? linkedConflictReason = await _periodRepo.GetLinkedRecordsConflictReasonAsync(period.PeriodId, cancellationToken);

            if (linkedConflictReason != null)
            {
                return Result<bool>.Failure(
                    $"لا يمكن تعطيل الوردية لوجود {linkedConflictReason} مرتبطة بها. يجب إغلاقها نظامياً بدلاً من تعطيلها.", 409);
            }

            // 4. تطبيق التعطيل المنطقي المطابق لقيد CK_Periods_Deactivation
            DateTime now = _dateTime.Now;

            period.IsActive = false;
            period.DeactivatedByUserId = _user.UserId;
            period.DeactivatedDate = now;
            period.LastModified = now;
            period.UserModified = _user.UserId;

            await _periodRepo.SaveChangesAsync();

            return Result<bool>.Success(true, 200, "تم تعطيل الوردية الفارغة بنجاح وتحرير جهاز الكاشير.");
        }
    }
}
