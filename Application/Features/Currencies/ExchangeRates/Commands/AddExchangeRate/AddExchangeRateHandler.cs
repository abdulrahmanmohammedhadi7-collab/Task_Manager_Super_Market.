using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Currencies.ExchangeRates.Commands.AddExchangeRate
{
    public class AddExchangeRateCommandHandler : IRequestHandler<AddExchangeRateCommand, Result<int>>
    {
        private readonly IExchangeRateRepository _repository;
        private readonly IGenericRepository<Currency> _currencyRepository;
        private readonly ICurrentUserService _currentUserService;
        private readonly IExchangeRateCacheService _exchangeCache;
        private readonly IDateTimeProvider _dateTime;
        private readonly IUnitOfWork _unitOfWork;



        public AddExchangeRateCommandHandler(
            IExchangeRateCacheService exchangeRateCacheService,
            IExchangeRateRepository repository,
            IGenericRepository<Currency> currencyRepository,
            ICurrentUserService currentUserService,
            IDateTimeProvider dateTime,
            IUnitOfWork unitOfWork)
        {
            _repository = repository;
            _currencyRepository = currencyRepository;
            _currentUserService = currentUserService;
            _exchangeCache = exchangeRateCacheService;
            _dateTime = dateTime;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<int>> Handle(AddExchangeRateCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUserService.UserId;
            if (adminId <= 0)
                return Result<int>.Failure("بيانات المستخدم غير صالحة.", 401);

            // 1. فحص وجود العملة
            var currency = await _currencyRepository.GetAsync(
                       predicate: c => c.CurrencyId == request.CurrencyId,
                       selector: c => new { c.IsActive, c.IsBase, c.CurrencyName });

            if (currency == null)
                return Result<int>.Failure("لا يمكن اضافة سعر صرف جديد للعملة لانها غير موجودة", 404);

            if (!currency.IsActive)
                return Result<int>.Failure($"العملة ({currency.CurrencyName}) معطّلة حالياً ولا يمكن تحديث سعر صرفها.", 400);

            // 2. 🚨 القاعدة الذهبية: لا يمكن تغيير سعر صرف العملة الأساسية (لأن صرفها دائماً 1)!
            if (currency.IsBase)
                return Result<int>.Failure("لا يمكن اضافة سعر صرف جديد للعملة الاساسية");

            DateTime now = _dateTime.Now;

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                var currentRate = await _repository.GetTrackedAsync(
                    r => r.CurrencyId == request.CurrencyId && r.IsCurrent && r.IsActive);

                DateTime effectiveTime = now;

                if (currentRate != null)
                {
                    if (currentRate.RateToLocal == request.RateToLocal)
                    {
                        await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                        return Result<int>.Failure("سعر الصرف الجديد مطابق للسعر الحالي المسجل بالفعل.", 400);
                    }

                    effectiveTime = now < currentRate.EffectiveDate ? currentRate.EffectiveDate : now;
                    currentRate.IsCurrent = false;
                    currentRate.EndDate = effectiveTime; // ✅ يحقق قيد CK_ExchangeRates_CurrentSync
                    currentRate.LastModified = now;
                    currentRate.UserModified = adminId;
                }

                var newRate = new ExchangeRate
                {
                    CurrencyId = request.CurrencyId,
                    RateToLocal = request.RateToLocal,
                    EffectiveDate = effectiveTime,
                    EndDate = null,
                    IsCurrent = true,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = adminId,
                    LastModified = now,
                    UserModified = adminId
                };

                await _repository.AddAsync(newRate);
                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                // 3. مسح الكاش فوراً
                _exchangeCache.ClearCache();

                return Result<int>.Success(newRate.RateId, 201, $"تم اعتماد سعر الصرف الجديد للعملة ({currency.CurrencyName}) بنجاح.");
            }
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                return Result<int>.Failure($"حدث خطأ داخلي أثناء تحديث سعر الصرف: {ex.Message}", 500);
            }
        }
    }
}
