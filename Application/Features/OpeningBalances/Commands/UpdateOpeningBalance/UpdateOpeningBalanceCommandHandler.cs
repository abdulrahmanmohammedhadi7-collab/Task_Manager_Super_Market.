

using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using MediatR;

namespace Application.Features.OpeningBalances.Commands.UpdateOpeningBalance
{
    public class UpdateOpeningBalanceCommandHandler : IRequestHandler<UpdateOpeningBalanceCommand, Result<bool>>
    {
        private readonly IOpeningBalanceRepository _openingBalanceRepo;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeProvider _dateTime;



        public UpdateOpeningBalanceCommandHandler(IOpeningBalanceRepository repository, ICurrentUserService currentUser,IDateTimeProvider dateTime)
        {
            _openingBalanceRepo = repository;
            _currentUser = currentUser;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(UpdateOpeningBalanceCommand request, CancellationToken cancellationToken)
        {
            // 1. جلب السجل للتأكد من وجوده
            var openingBalance = await _openingBalanceRepo.GetByIdAsync(request.BalanceId);

            if ((request.CustomerId.HasValue && openingBalance!.CustomerId != request.CustomerId.Value)
             || (request.SupplierId.HasValue && openingBalance!.SupplierId != request.SupplierId.Value))
                return Result<bool>.Failure("سجل الرصيد الافتتاحي لا يتبع لهذا الحساب.", 403);

            if (openingBalance == null)
                return Result<bool>.Failure("الرصيد الافتتاحي غير موجود.", 404);

            if (!openingBalance.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل رصيد افتتاحي معطل. قم بإعادة تفعيله أولاً.", 400);

            // 🌟 2. الفحص المحاسبي (Business Rule): هل يمتلك هذا الحساب حركات فعلية (فواتير/سندات)؟
            bool hasTransactions = await _openingBalanceRepo.HasFinancialTransactionsAsync(openingBalance.SupplierId, openingBalance.CustomerId);
            if (hasTransactions)
            {
                return Result<bool>.Failure("لا يمكن تعديل رصيد الافتتاحي، لوجود حركات مالية مسجلة مسبقاً (فواتير او سندات). يجب عمل تسوية أو سند بدلاً من تعديل الأساس.", 400);
            }

            // 3. التحديث المسموح (المبلغ فقط)
            openingBalance.Amount = request.NewAmount;
            openingBalance.LastModified = _dateTime.Now;
            openingBalance.UserModified = _currentUser.UserId;

            // لا نستخدم UpdateAsync كالمعتاد
            await _openingBalanceRepo.SaveChangesAsync();

            return Result<bool>.Success(true);
        }
    }
}
