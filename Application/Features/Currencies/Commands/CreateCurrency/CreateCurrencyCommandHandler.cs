using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Currencies.Commands.CreateCurrency
{
    public class CreateCurrencyHandler : IRequestHandler<CreateCurrencyCommand, Result<int>>
    {
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly IExchangeRateRepository _exchangeRateRepo;
        private readonly IExchangeRateCacheService _exchangeCache;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeProvider _dateTime;
        private readonly IUnitOfWork _unitOfWork;

        public CreateCurrencyHandler(
            IGenericRepository<Currency> currencyRepo,
            IExchangeRateRepository exchangeRateRepo,
            IExchangeRateCacheService exchangeCache,
            ICurrentUserService currentUser,
            IDateTimeProvider dateTime,
            IUnitOfWork unitOfWork)
        {
            _currencyRepo = currencyRepo;
            _exchangeRateRepo = exchangeRateRepo;
            _exchangeCache = exchangeCache;
            _currentUser = currentUser;
            _dateTime = dateTime;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<int>> Handle(CreateCurrencyCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<int>.Failure("بيانات المستخدم غير صالحة.", 401);

            string normalizedCode = request.CurrencyCode.Trim().ToUpperInvariant();
            string normalizedName = request.CurrencyName.Trim();
            string? normalizedSymbol = string.IsNullOrWhiteSpace(request.Symbol) ? null : request.Symbol.Trim();

            DateTime now = _dateTime.Now;

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                var currency = new Currency
                {
                    CurrencyCode = normalizedCode,
                    CurrencyName = normalizedName,
                    Symbol = normalizedSymbol,
                    IsBase = false, // لا يمكن إنشاء عملة أساسية ثانية (UIX_OnlyOneBaseCurrency)
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = adminId,
                    LastModified = now,
                    UserModified = adminId
                };

                await _currencyRepo.AddAsync(currency);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                // إذا أرسل المدير سعر صرف افتتاحي، نسجله مباشرة في ExchangeRates ضمن نفس المعاملة الذرية
                if (request.InitialExchangeRate.HasValue)
                {
                    await _exchangeRateRepo.AddAsync(new ExchangeRate
                    {
                        CurrencyId = currency.CurrencyId,
                        RateToLocal = request.InitialExchangeRate.Value,
                        EffectiveDate = now,
                        EndDate = null,
                        IsCurrent = true,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = adminId,
                        LastModified = now,
                        UserModified = adminId
                    });
                }

                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                if (request.InitialExchangeRate.HasValue)
                    _exchangeCache.ClearCache();

                return Result<int>.Success(currency.CurrencyId,201,$"تمت إضافة العملة ({normalizedName} - {normalizedCode}) بنجاح.");
            }
            catch (Exception ex)
            {
                try { await _unitOfWork.RollbackTransactionAsync(CancellationToken.None); } catch { }
                return Result<int>.Failure($"حدث خطأ داخلي أثناء إضافة العملة: {ex.Message}", 500);
            }
        }
    }
}
