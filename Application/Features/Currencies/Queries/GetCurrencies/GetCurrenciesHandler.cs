using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Currencies.Queries.GetCurrencies
{
    public class GetCurrenciesHandler : IRequestHandler<GetCurrenciesQuery, IReadOnlyList<CurrencyDto>>
    {
        private readonly IGenericRepository<Currency> _repository;

        public GetCurrenciesHandler(IGenericRepository<Currency> repository) => _repository = repository;

        public async Task<IReadOnlyList<CurrencyDto>> Handle(GetCurrenciesQuery request, CancellationToken cancellationToken)
        {
            var currencies = await _repository.GetAllAsync();

            return currencies.Select(c => new CurrencyDto
            {
                CurrencyId = c.CurrencyId,
                CurrencyCode = c.CurrencyCode,
                CurrencyName = c.CurrencyName,
                Symbol = c.Symbol,
                IsBase = c.IsBase,
                IsActive = c.IsActive
            }).ToList();
        }
    }
}
