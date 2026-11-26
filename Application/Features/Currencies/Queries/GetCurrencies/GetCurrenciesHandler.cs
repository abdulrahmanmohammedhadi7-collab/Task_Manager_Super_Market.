using Application.Common.Models;
using Application.DTOs.Currencies;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Currencies.Queries.GetCurrencies
{
    public class GetCurrenciesHandler : IRequestHandler<GetCurrenciesQuery, Result<IReadOnlyList<CurrencyDto>>>
    {
        private readonly IGenericRepository<Currency> _repository;

        public GetCurrenciesHandler(IGenericRepository<Currency> repository) => _repository = repository;

        public async Task<Result<IReadOnlyList<CurrencyDto>>> Handle(GetCurrenciesQuery request, CancellationToken cancellationToken)
        {
            var currencies = await _repository.GetAllAsync(c => new CurrencyDto
            (        
              c.CurrencyId,
              c.CurrencyCode,
              c.CurrencyName,
              c.Symbol,
              c.IsBase,
              c.IsActive
            ), orderBy: q => q.OrderByDescending(c => c.IsBase).ThenBy(c => c.CurrencyId));


            return Result<IReadOnlyList<CurrencyDto>>.Success(currencies);


        }
    }
}
