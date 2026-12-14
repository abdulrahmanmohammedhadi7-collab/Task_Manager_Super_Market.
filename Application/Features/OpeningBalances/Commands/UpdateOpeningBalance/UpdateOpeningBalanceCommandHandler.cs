using Application.Common.Models;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using MediatR;

namespace Application.Features.OpeningBalances.Commands.UpdateOpeningBalance
{
    public class UpdateOpeningBalanceCommandHandler : IRequestHandler<UpdateOpeningBalanceCommand, Result<bool>>
    {
        private readonly IOpeningBalanceRepository _openingBalanceRepo;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeProvider _dateTime;

        public UpdateOpeningBalanceCommandHandler(
            IOpeningBalanceRepository repository,
            ICurrentUserService currentUser,
            IDateTimeProvider dateTime)
        {
            _openingBalanceRepo = repository;
            _currentUser = currentUser;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(UpdateOpeningBalanceCommand request, CancellationToken cancellationToken)
        {
            int userId = _currentUser.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            // 1. جلب السجل والتأكد من وجوده أولاً قبل قراءة أي خاصية منه!
            var openingBalance = await _openingBalanceRepo.GetByIdAsync(request.BalanceId);

            // ✅ إصلاح الخطأ الحرج: فحص null قبل فحص ملكية العميل/المورد
            if (openingBalance == null)
                return Result<bool>.Failure("الرصيد الافتتاحي غير موجود.", 404);

            if ((request.CustomerId.HasValue && openingBalance.CustomerId != request.CustomerId.Value)
             || (request.SupplierId.HasValue && openingBalance.SupplierId != request.SupplierId.Value))
                return Result<bool>.Failure("سجل الرصيد الافتتاحي لا يتبع لهذا الحساب.", 403);

            if (!openingBalance.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل رصيد افتتاحي معطل. قم بإعادة تفعيله أولاً.", 400);

            if (openingBalance.CustomerId.HasValue && openingBalance.CurrencyId != CurrencyConsts.YER)
                return Result<bool>.Failure("أرصدة العملاء الافتتاحية يجب أن تكون بالريال اليمني فقط.", 400);

            // 2. الفحص المحاسبي: منع التعديل إذا كان للحساب حركات مالية مسجلة مسبقاً
            bool hasTransactions = await _openingBalanceRepo.HasFinancialTransactionsAsync(
                openingBalance.SupplierId, openingBalance.CustomerId);

            if (hasTransactions)
            {
                return Result<bool>.Failure(
                    "لا يمكن تعديل رصيد الافتتاحي، لوجود حركات مالية مسجلة مسبقاً (فواتير او سندات). يجب عمل تسوية أو سند بدلاً من تعديل الأساس.", 400);
            }

            // 3. التحديث المسموح (المبلغ فقط مقرباً لخانتين)
            openingBalance.Amount = MoneyCalculator.RoundDecimal(request.NewAmount);
            openingBalance.LastModified = _dateTime.Now;
            openingBalance.UserModified = userId;

            await _openingBalanceRepo.SaveChangesAsync();

            return Result<bool>.Success(true);
        }
    }
}