using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Currencies.ExchangeRates.Queries.GetCurrentExchangeRates
{
    public class GetCurrentExchangeRatesHandler : IRequestHandler<GetCurrentExchangeRatesQuery, Result<IReadOnlyList<CurrentExchangeRateDto>>>
    {
        private readonly IExchangeRateRepository _repo;
        public GetCurrentExchangeRatesHandler(IExchangeRateRepository repo) => _repo = repo;

        public async Task<Result<IReadOnlyList<CurrentExchangeRateDto>>> Handle(GetCurrentExchangeRatesQuery request, CancellationToken cancellationToken)
        {
            var exchangeRates = await _repo.GetAllAsync(

                selector: e => new CurrentExchangeRateDto
                (
                     e.RateId,
                     e.CurrencyId,
                     e.Currency.CurrencyCode,
                     e.Currency.CurrencyName,
                     e.RateToLocal,
                    e.EffectiveDate
                
                ), predicate: u => u.IsCurrent == true && u.IsActive == true && u.Currency.IsActive == true
                                , orderBy: q => q.OrderBy(e => e.CurrencyId));

            return Result<IReadOnlyList<CurrentExchangeRateDto>>.Success(exchangeRates);
        }
    }
}

