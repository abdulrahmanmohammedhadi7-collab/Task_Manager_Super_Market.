using Application.Exceptions;
using Application.Interfaces;
using Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.ExchangeRates.Commands.AddExchangeRate
{
    public class AddExchangeRateHandler : IRequestHandler<AddExchangeRateCommand, bool>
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

        public async Task<bool> Handle(AddExchangeRateCommand request, CancellationToken cancellationToken)
        {
            // 1. فحص وجود العملة
            var currency = await _currencyRepository.GetByIdAsync(request.CurrencyId);
            if (currency == null)
                throw new NotFoundException(nameof(Currency),request.CurrencyId);

            // 2. 🚨 القاعدة الذهبية: لا يمكن تغيير سعر صرف العملة الأساسية (لأن صرفها دائماً 1)!
            if (currency.IsBase)
                throw new BadRequestException("لا يمكن إدخال سعر صرف للعملة الأساسية (الريال اليمني)، لأن سعرها ثابت دائماً.");

            // 3. 🌟 استدعاء الـ Stored Procedure (سيتكفل بإغلاق السعر القديم وإدراج الجديد)
            int currentUserId = _currentUserService.UserId;
            await _repository.AddNewExchangeRateAsync(request.CurrencyId, request.RateToLocal, currentUserId);

            return true;
        }
    }
}
