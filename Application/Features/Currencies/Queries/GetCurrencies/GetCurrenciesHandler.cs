using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.Currencies.Queries.GetCurrencies
{
    public class GetCurrenciesHandler : IRequestHandler<GetCurrenciesQuery, IReadOnlyList<CurrencyDto>>
    {
        private readonly IGenericRepository<Currency> _repository;

        public GetCurrenciesHandler(IGenericRepository<Currency> repository) => _repository = repository;

        public async Task<IReadOnlyList<CurrencyDto>> Handle(GetCurrenciesQuery request, CancellationToken cancellationToken)
        {
           return await _repository.GetAllAsync(c => new CurrencyDto
           {
               CurrencyId = c.CurrencyId,
               CurrencyCode = c.CurrencyCode,
               CurrencyName = c.CurrencyName,
               Symbol = c.Symbol,
               IsBase = c.IsBase,
               IsActive = c.IsActive
           });

          
        }
    }
}
