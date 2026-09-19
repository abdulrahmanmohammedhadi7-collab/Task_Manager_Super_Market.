
using Application.Common.Models;
using Application.Interfaces;
using MediatR;

namespace Application.Features.OpeningBalances.Commands.DeactivateOpeningBalance
{
    public class DeactivateOpeningBalanceHandler : IRequestHandler<DeactivateOpeningBalanceCommand, Result<bool>>
    {
        private readonly IOpeningBalanceRepository _OpeningBalancerepo;
        private readonly ICurrentUserService _user;

        public DeactivateOpeningBalanceHandler(IOpeningBalanceRepository repo, ICurrentUserService user)
        { _OpeningBalancerepo = repo; _user = user; }

        public async Task<Result<bool>> Handle(DeactivateOpeningBalanceCommand request, CancellationToken cancellationToken)
        {
            var OpeningBalance = await _OpeningBalancerepo.GetByIdAsync(request.Id);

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

            OpeningBalance.IsActive = false;
            OpeningBalance.DeactivatedByUserId = _user.UserId;
            OpeningBalance.DeactivatedDate = DateTime.UtcNow;
            OpeningBalance.LastModified = DateTime.UtcNow;
            OpeningBalance.UserModified = _user.UserId;

            await _OpeningBalancerepo.UpdateAsync(OpeningBalance);
            await _OpeningBalancerepo.SaveChangesAsync();

            return Result<bool>.Success(true);
        }
    }
}

