using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.Currencies.ExchangeRates.Queries.GetExchangeRateHistory
{
    public class GetExchangeRateHistoryHandler : IRequestHandler<GetExchangeRateHistoryQuery, IReadOnlyList<ExchangeRateHistoryDto>>
    {
        private readonly IExchangeRateRepository _repo;
        public GetExchangeRateHistoryHandler(IExchangeRateRepository repo) => _repo = repo;

        public async Task<IReadOnlyList<ExchangeRateHistoryDto>> Handle(GetExchangeRateHistoryQuery request, CancellationToken cancellationToken)
        {
         
            return await _repo.GetAllAsync(
                 e => new ExchangeRateHistoryDto
                 {
                     RateId = e.RateId,
                     CurrencyId = e.CurrencyId,
                     CurrencyCode = e.Currency.CurrencyCode,
                     CurrencyName = e.Currency.CurrencyName,
                     RateToLocal = e.RateToLocal,
                     EffectiveDate = e.EffectiveDate,
                     IsCurrent = e.IsCurrent,
                     CreatedByUsername = e.CreatedByNavigation.Username
                 },
                       e => e.CurrencyId == request.CurrencyId && e.IsActive == true,
                       q => q.OrderByDescending(e => e.EffectiveDate)

                );
        }
    }
}

