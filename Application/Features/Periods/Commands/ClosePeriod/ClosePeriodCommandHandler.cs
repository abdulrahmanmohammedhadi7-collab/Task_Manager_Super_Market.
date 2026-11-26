using Application.Common.Models;
using Application.DTOs.Periods;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;


namespace Application.Features.Periods.Commands.ClosePeriod
{
    public class ClosePeriodCommandHandler : IRequestHandler<ClosePeriodCommand, Result<ClosePeriodResultDto>>
    {
        private readonly IPeriodRepository _periodRepo;
        private readonly IGenericRepository<CashTransaction> _cashRepo;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;


        public ClosePeriodCommandHandler(
            IPeriodRepository periodRepo,
            IGenericRepository<CashTransaction> cashRepo,
            ICurrentUserService user,
            IUnitOfWork unitOfWork,IDateTimeProvider dateTime)
        {
            _periodRepo = periodRepo;
            _cashRepo = cashRepo;
            _user = user;
            _unitOfWork = unitOfWork;
            _dateTime = dateTime;
        }

        public async Task<Result<ClosePeriodResultDto>> Handle(ClosePeriodCommand request, CancellationToken cancellationToken)
        {

            // 1. جلب الوردية متتبعة للتعديل (Tracked)
            var period = await _periodRepo.GetTrackedAsync(p => p.PeriodId == request.PeriodId && p.IsActive);

            if (period == null)
                return Result<ClosePeriodResultDto>.Failure("الوردية المطلوبة غير موجودة أو معطلة.", 404);

            if (period.IsClosed)
                return Result<ClosePeriodResultDto>.Failure("هذه الوردية مغلقة مسبقاً ولا يمكن إغلاقها مرة أخرى.", 409);

            // 2. حساب النقد المتوقع في درج الصندوق الرئيسي (AccountId = 1) لهذه الوردية فقط
            var drawerMovements = await _cashRepo.GetAllAsync(
                selector: ct => new { ct.IsIncome, ct.AmountYer },
                predicate: ct => ct.PeriodId == period.PeriodId
                              && ct.AccountId == SystemAccountConsts.MainCashAccountId
                              && ct.IsActive);

            decimal netDrawerCashYER = drawerMovements.Sum(m => m.IsIncome ? m.AmountYer : -m.AmountYer);
            decimal expectedCashYER = MoneyCalculator.RoundDecimal(period.OpeningCashYer + netDrawerCashYER);
            decimal actualCashYER = MoneyCalculator.RoundDecimal(request.ActualCashYER);
            decimal differenceYER = MoneyCalculator.RoundDecimal(actualCashYER - expectedCashYER);

            // 3. ضبط التوقيت مع حماية قيد CK_Period_ClosedAfterOpen (ClosedAt >= StartDate)
            DateTime now = _dateTime.Now;
            if (now < period.StartDate)
                now = period.StartDate;

            await _unitOfWork.BeginTransactionAsync(cancellationToken);

            try
            {
                // ==========================================
                // 4. تحديث بيانات إغلاق الوردية
                // ==========================================

                period.ClosedAt = now;
                period.ClosedByUserId = _user.UserId;
                period.ExpectedCashYer = expectedCashYER;
                period.ActualCashYer = actualCashYER;

                period.ClosingNotes = string.IsNullOrWhiteSpace(request.ClosingNotes)
                    ? null
                    : request.ClosingNotes.Trim();

                period.IsClosed = true;
                period.LastModified = now;
                period.UserModified = _user.UserId;

                // ==========================================
                // 5. تسجيل حركة التسوية عند وجود فرق
                // ==========================================

                CashTransaction? adjustmentTransaction = null;

                if (differenceYER != 0m)
                {
                    bool isOverage = differenceYER > 0m;
                    decimal absDiff = Math.Abs(differenceYER);

                    string diffTypeText = isOverage ? "زيادة" : "عجز";

                    adjustmentTransaction = new CashTransaction
                    {
                        PeriodId = period.PeriodId,
                        CurrencyId = CurrencyConsts.YER,
                        MethodId = PaymentMethodConsts.Cash,
                        AccountId = SystemAccountConsts.MainCashAccountId,

                        TransactionType = TransactionTypes.Adjustment,

                        CashFlowDirection = isOverage
                            ? CashFlowDirections.In
                            : CashFlowDirections.Out,

                        IsIncome = isOverage,

                        OriginalAmount = absDiff,
                        ExchangeRateUsed = 1m,
                        AmountYer = absDiff,

                        TransactionDate = now,

                        Notes = $"تسوية {diffTypeText} إغلاق الوردية رقم {period.PeriodId} ({period.Name})",

                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = _user.UserId,
                        LastModified = now,
                        UserModified = _user.UserId
                    };

                    await _cashRepo.AddAsync(adjustmentTransaction);
                }

                // ==========================================
                // 6. حفظ التغييرات واعتماد Transaction
                // ==========================================

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                // ==========================================
                // 7. إرجاع النتيجة
                // ==========================================

                var resultDto = new ClosePeriodResultDto(
                    PeriodId: period.PeriodId,
                    PeriodName: period.Name,
                    StartDate: period.StartDate,
                    ClosedAt: now,
                    OpeningCashYER: period.OpeningCashYer,
                    ExpectedCashYER: expectedCashYER,
                    ActualCashYER: actualCashYER,
                    DifferenceYER: differenceYER,
                    AdjustmentTransactionId: adjustmentTransaction?.TransactionId
                );

                return Result<ClosePeriodResultDto>.Success(
                    resultDto,
                    200,
                    "تم إغلاق الوردية وتسوية الصندوق بنجاح."
                );
            }
            catch 
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);

                return Result<ClosePeriodResultDto>.Failure(
                    "حدث خطأ أثناء إغلاق الوردية وتسوية الصندوق.",
                    500
                );
            }
        }
    }
}