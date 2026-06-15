using Application.Interfaces;
using Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Currencies.Commands.CreateCurrency
{
    public class CreateCurrencyHandler : IRequestHandler<CreateCurrencyCommand, int>
    {
        private readonly ICurrencyRepository _repository;
        private readonly ICurrentUserService _currentUser;

        public CreateCurrencyHandler(ICurrencyRepository repository, ICurrentUserService currentUser)
        {
            _repository = repository;
            _currentUser = currentUser;
        }

        public async Task<int> Handle(CreateCurrencyCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;

            var currency = new Currency
            {
                CurrencyCode = request.CurrencyCode.ToUpper(),
                CurrencyName = request.CurrencyName.Trim(),
                Symbol = request.Symbol.Trim(),
                IsActive = true,
                IsBase = false, // 🌟 لا يمكن إضافة عملة أساسية جديدة أبداً!

                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };

            await _repository.AddAsync(currency);
            await _repository.SaveChangesAsync();

            return currency.CurrencyId;
        }
    }
}