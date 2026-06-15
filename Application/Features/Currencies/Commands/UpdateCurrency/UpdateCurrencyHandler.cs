using Application.Exceptions;
using Application.Interfaces;
using Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Currencies.Commands.UpdateCurrency
{
    public class UpdateCurrencyHandler : IRequestHandler<UpdateCurrencyCommand, int>
    {
        private readonly ICurrencyRepository _repository;
        private readonly ICurrentUserService _currentUser;

        public UpdateCurrencyHandler(ICurrencyRepository repository, ICurrentUserService currentUser)
        {
            _repository = repository;
            _currentUser = currentUser;
        }

        public async Task<int> Handle(UpdateCurrencyCommand request, CancellationToken cancellationToken)
        {
            // 1. جلب العملة 
            var currency = await _repository.GetByIdAsync(request.CurrencyId);
            if (currency == null) throw new NotFoundException(nameof(Currency), request.CurrencyId);

            if (!currency.IsActive)
                throw new BadRequestException("لا يمكن تعديل عملة غير نشطة"); 

            currency.CurrencyCode = request.CurrencyCode.ToUpper();
            currency.CurrencyName = request.CurrencyName.Trim();
            currency.Symbol = request.Symbol.Trim();

            currency.LastModified = DateTime.UtcNow;
            currency.UserModified = _currentUser.UserId;

            await _repository.UpdateAsync(currency);
            await _repository.SaveChangesAsync();

            return currency.CurrencyId;
        }
    }
}