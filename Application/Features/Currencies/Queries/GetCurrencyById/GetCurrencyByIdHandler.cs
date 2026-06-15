using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Currencies.Queries.GetCurrencyById
{

    public class GetCurrencyByIdHandler : IRequestHandler<GetCurrencyByIdQuery, CurrencyDetailsDto>
    {
        private readonly IGenericRepository<Currency> _repository;

        public GetCurrencyByIdHandler(IGenericRepository<Currency> repository) => _repository = repository;

        public async Task<CurrencyDetailsDto> Handle(GetCurrencyByIdQuery request, CancellationToken cancellationToken)
        {
            // استخدام GetAsync الصاروخية مع AsNoTracking
            var currency = await _repository.GetAsync(c => c.CurrencyId == request.CurrencyId);

            if (currency == null)
                throw new NotFoundException(nameof(Currency),request.CurrencyId);

            return new CurrencyDetailsDto
            {
                CurrencyId = currency.CurrencyId,
                CurrencyCode = currency.CurrencyCode,
                CurrencyName = currency.CurrencyName,
                Symbol = currency.Symbol,
                IsBase = currency.IsBase,
                IsActive = currency.IsActive,
                CreatedAt = currency.CreatedAt,
                CreatedBy = currency.CreatedBy,
                LastModified = currency.LastModified,
                UserModified = currency.UserModified,
                DeactivatedByUserId = currency.DeactivatedByUserId,
                DeactivatedDate = currency.DeactivatedDate
            };
        }
    }
}
