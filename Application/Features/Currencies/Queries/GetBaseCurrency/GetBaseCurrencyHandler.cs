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

namespace Application.Features.Currencies.Queries.GetBaseCurrency
{
    public class GetBaseCurrencyHandler : IRequestHandler<GetBaseCurrencyQuery, CurrencyDto>
    {
        private readonly IGenericRepository<Currency> _repository;

        public GetBaseCurrencyHandler(IGenericRepository<Currency> repository)
        {
            _repository = repository;
        }

        public async Task<CurrencyDto> Handle(GetBaseCurrencyQuery request, CancellationToken cancellationToken)
        {
            var baseCurrency = await _repository.GetAsync(c => c.IsBase == true);

            if (baseCurrency == null)
                throw new NotFoundException("لا توجد عملة أساسية مُعرفة في النظام! יرجى مراجعة الإدارة.");

            return new CurrencyDto
            {
                CurrencyId = baseCurrency.CurrencyId,
                CurrencyCode = baseCurrency.CurrencyCode,
                CurrencyName = baseCurrency.CurrencyName,
                Symbol = baseCurrency.Symbol,
                IsBase = baseCurrency.IsBase,
                IsActive = baseCurrency.IsActive
            };
        }
    }
}
