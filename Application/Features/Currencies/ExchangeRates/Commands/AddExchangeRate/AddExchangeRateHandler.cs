using Application.Common.Models;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.Currencies.ExchangeRates.Commands.AddExchangeRate
{
    public class AddExchangeRateHandler : IRequestHandler<AddExchangeRateCommand, Result<bool>>
    {
        private readonly IExchangeRateRepository _repository;
        private readonly IGenericRepository<Currency> _currencyRepository; 
        private readonly ICurrentUserService _currentUserService;

        public AddExchangeRateHandler(
            IExchangeRateRepository repository,
            IGenericRepository<Currency> currencyRepository,
            ICurrentUserService currentUserService)
        {
            _repository = repository;
            _currencyRepository = currencyRepository;
            _currentUserService = currentUserService;
        }

        public async Task<Result<bool>> Handle(AddExchangeRateCommand request, CancellationToken cancellationToken)
        {
            // 1. فحص وجود العملة
            var currency = await _currencyRepository.GetByIdAsync(request.CurrencyId);

            if (currency == null)
                return Result<bool>.Failure("لا يمكن اضافة سعر صرف جديد للعملة لانها غير موجودة", 404);

            // 2. 🚨 القاعدة الذهبية: لا يمكن تغيير سعر صرف العملة الأساسية (لأن صرفها دائماً 1)!
            if (currency.IsBase)
                return Result<bool>.Failure("لا يمكن اضافة سعر صرف جديد للعملة الاساسية");

            // 3. 🌟 استدعاء الـ Stored Procedure (سيتكفل بإغلاق السعر القديم وإدراج الجديد)
            int currentUserId = _currentUserService.UserId;
            await _repository.AddNewExchangeRateAsync(request.CurrencyId, request.RateToLocal, currentUserId);

            return Result<bool>.Success(true,201);
        }
    }
}
