using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using MediatR;

namespace Application.Features.OpeningBalances.Commands.DeactivateOpeningBalance
{
    public class DeactivateOpeningBalanceCommandHandler : IRequestHandler<DeactivateOpeningBalanceCommand, Result<bool>>
    {
        private readonly IOpeningBalanceRepository _openingBalanceRepo;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;

        public DeactivateOpeningBalanceCommandHandler(
            IOpeningBalanceRepository repo,
            ICurrentUserService user,
            IDateTimeProvider dateTime)
        {
            _openingBalanceRepo = repo;
            _user = user;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(DeactivateOpeningBalanceCommand request, CancellationToken cancellationToken)
        {
            int userId = _user.UserId;
            if (userId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var openingBalance = await _openingBalanceRepo.GetByIdAsync(request.Id);

            // ✅ إصلاح الخطأ الحرج: فحص null قبل قراءة CustomerId / SupplierId
            if (openingBalance == null)
                return Result<bool>.Failure("سجل الرصيد الافتتاحي غير موجود.", 404);

            if ((request.CustomerId.HasValue && openingBalance.CustomerId != request.CustomerId.Value)
             || (request.SupplierId.HasValue && openingBalance.SupplierId != request.SupplierId.Value))
                return Result<bool>.Failure("سجل الرصيد الافتتاحي لا يتبع لهذا الحساب.", 403);

            if (!openingBalance.IsActive)
                return Result<bool>.SuccessWithNote(true, true, "الرصيد الافتتاحي معطل مسبقاً.");

            bool hasTransactions = await _openingBalanceRepo.HasFinancialTransactionsAsync(
                openingBalance.SupplierId, openingBalance.CustomerId);

            if (hasTransactions)
            {
                return Result<bool>.Failure(
                    "لا يمكن إلغاء الرصيد الافتتاحي لأن هذا الحساب لديه حركات مالية مسجلة. إلغاء الرصيد قد يؤدي إلى عدم دقة الرصيد الحالي.", 400);
            }

            DateTime now = _dateTime.Now;

            openingBalance.IsActive = false;
            openingBalance.DeactivatedByUserId = userId;
            openingBalance.DeactivatedDate = now;
            openingBalance.LastModified = now;
            openingBalance.UserModified = userId;

            await _openingBalanceRepo.SaveChangesAsync();

            return Result<bool>.Success(true);
        }
    }
}