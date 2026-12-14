using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Currencies.Commands.ReactivateCurrency
{

    public class ReactivateCurrencyHandler : IRequestHandler<ReactivateCurrencyCommand, Result<bool>>
    {
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly IExchangeRateCacheService _exchangeCache;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeProvider _dateTime;

        public ReactivateCurrencyHandler(
            IGenericRepository<Currency> currencyRepo,
            IExchangeRateCacheService exchangeCache,
            ICurrentUserService currentUser,
            IDateTimeProvider dateTime)
        {
            _currencyRepo = currencyRepo;
            _exchangeCache = exchangeCache;
            _currentUser = currentUser;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(ReactivateCurrencyCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var currency = await _currencyRepo.GetTrackedAsync(c => c.CurrencyId == request.CurrencyId);
            if (currency == null)
                return Result<bool>.Failure("العملة المطلوبة غير موجودة.", 404);

            if (currency.IsActive)
                return Result<bool>.Failure("العملة مفعّلة مسبقاً.", 409);

            currency.IsActive = true;
            currency.DeactivatedByUserId = null;
            currency.DeactivatedDate = null;
            currency.LastModified = _dateTime.Now;
            currency.UserModified = adminId;

            await _currencyRepo.SaveChangesAsync();

            // مسح كاش أسعار الصرف لإعادة تفعيل سعرها الحالي إن وُجد
            _exchangeCache.ClearCache();

            return Result<bool>.Success(true, 200, $"تمت إعادة تفعيل العملة ({currency.CurrencyName}) بنجاح.");
        }
    }
}
