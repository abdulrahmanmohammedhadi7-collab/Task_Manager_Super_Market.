using Application.DTOs;
using Application.Interfaces;
using MediatR;


namespace Application.Features.Currencies.ExchangeRates.Queries.GetCurrentExchangeRates
{
    public class GetCurrentExchangeRatesHandler : IRequestHandler<GetCurrentExchangeRatesQuery, IReadOnlyList<CurrentExchangeRateDto>>
    {
        private readonly IExchangeRateRepository _repo;
        public GetCurrentExchangeRatesHandler(IExchangeRateRepository repo) => _repo = repo;

        public async Task<IReadOnlyList<CurrentExchangeRateDto>> Handle(GetCurrentExchangeRatesQuery request, CancellationToken cancellationToken)
        {
            return await _repo.GetAllAsync(
                
                selector: e => new CurrentExchangeRateDto
                {

                    RateId = e.RateId,
                    CurrencyId = e.CurrencyId,
                    CurrencyCode = e.Currency.CurrencyCode,
                    CurrencyName = e.Currency.CurrencyName,
                    RateToLocal = e.RateToLocal,
                    EffectiveDate = e.EffectiveDate



                }
                , predicate: u => u.IsCurrent == true && u.IsActive == true && u.Currency.IsActive == true );
        }
    }
}

