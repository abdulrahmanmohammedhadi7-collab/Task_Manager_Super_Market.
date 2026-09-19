

using Application.Common.Models;
using Application.Interfaces;
using MediatR;

namespace Application.Features.OpeningBalances.Commands.UpdateOpeningBalance
{
    public class UpdateOpeningBalanceHandler : IRequestHandler<UpdateOpeningBalanceCommand, Result<bool>>
    {
        private readonly IOpeningBalanceRepository _openingBalanceRepo;
        private readonly ICurrentUserService _currentUser;

        public UpdateOpeningBalanceHandler(IOpeningBalanceRepository repository, ICurrentUserService currentUser)
        {
            _openingBalanceRepo = repository;
            _currentUser = currentUser;
        }

        public async Task<Result<bool>> Handle(UpdateOpeningBalanceCommand request, CancellationToken cancellationToken)
        {
            // 1. جلب السجل للتأكد من وجوده
            var openingBalance = await _openingBalanceRepo.GetByIdAsync(request.BalanceId);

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
            openingBalance.LastModified = DateTime.UtcNow;
            openingBalance.UserModified = _currentUser.UserId;

            // لا نستخدم UpdateAsync كالمعتاد
            await _openingBalanceRepo.SaveChangesAsync();

            return Result<bool>.Success(true);
        }
    }
}
