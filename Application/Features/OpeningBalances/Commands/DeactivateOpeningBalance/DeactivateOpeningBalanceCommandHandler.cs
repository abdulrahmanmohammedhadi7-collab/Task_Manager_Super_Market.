
using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.OpeningBalances.Commands.DeactivateOpeningBalance
{
    public class DeactivateOpeningBalanceCommandHandler : IRequestHandler<DeactivateOpeningBalanceCommand, Result<bool>>
    {
        private readonly IOpeningBalanceRepository _OpeningBalancerepo;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;


        public DeactivateOpeningBalanceCommandHandler(
            IOpeningBalanceRepository repo, ICurrentUserService user,IDateTimeProvider dateTime)
        { _OpeningBalancerepo = repo; _user = user; _dateTime = dateTime; }

        public async Task<Result<bool>> Handle(DeactivateOpeningBalanceCommand request, CancellationToken cancellationToken)
        {
            var OpeningBalance = await _OpeningBalancerepo.GetByIdAsync(request.Id);

            if ((request.CustomerId.HasValue && OpeningBalance!.CustomerId != request.CustomerId.Value)
              || (request.SupplierId.HasValue && OpeningBalance!.SupplierId != request.SupplierId.Value))
                return Result<bool>.Failure("سجل الرصيد الافتتاحي لا يتبع لهذا الحساب.", 403);

            if (OpeningBalance == null)
                return Result<bool>.Failure("سجل الرصيد الافتتاحي غير موجود.", 404);

            if (!OpeningBalance.IsActive)
                return Result<bool>.SuccessWithNote(true, true, " الرصيد الافتتاحي معطل مسبقاً.");

            // 🌟 حماية النظام (The Guard)
            bool hasTransactions = await _OpeningBalancerepo.HasFinancialTransactionsAsync(OpeningBalance.SupplierId, OpeningBalance.CustomerId);
            if (hasTransactions)
            {
                return Result<bool>.Failure("لا يمكن إلغاء الرصيد الافتتاحي لأن هذا الحساب لديه حركات مالية مسجلة. إلغاء الرصيد قد يؤدي إلى عدم دقة الرصيد الحالي.", 400);
            }

            DateTime now = _dateTime.Now;

            OpeningBalance.IsActive = false;
            OpeningBalance.DeactivatedByUserId = _user.UserId;
            OpeningBalance.DeactivatedDate = now;
            OpeningBalance.LastModified = now;
            OpeningBalance.UserModified = _user.UserId;

            await _OpeningBalancerepo.SaveChangesAsync();

            return Result<bool>.Success(true);
        }
    }
}

