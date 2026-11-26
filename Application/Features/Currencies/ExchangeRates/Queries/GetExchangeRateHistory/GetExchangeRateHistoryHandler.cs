using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Currencies.ExchangeRates.Queries.GetExchangeRateHistory
{
    public class GetExchangeRateHistoryHandler : IRequestHandler<GetExchangeRateHistoryQuery, Result<IReadOnlyList<ExchangeRateHistoryDto>>>
    {
        private readonly IExchangeRateRepository _repo;
        public GetExchangeRateHistoryHandler(IExchangeRateRepository repo) => _repo = repo;

        public async Task<Result<IReadOnlyList<ExchangeRateHistoryDto>>> Handle(GetExchangeRateHistoryQuery request, CancellationToken cancellationToken)
        {
            if (request.CurrencyId <= 0)
                return Result<IReadOnlyList<ExchangeRateHistoryDto>>.Failure("معرّف العملة غير صالح.");

            var exchangeRates = await _repo.GetAllAsync(
                 e => new ExchangeRateHistoryDto
                 (               
                     e.RateId,
                     e.CurrencyId,
                     e.Currency.CurrencyCode,
                     e.Currency.CurrencyName,
                     e.RateToLocal,
                     e.EffectiveDate,
                     e.IsCurrent,
                     e.CreatedByNavigation.Username
                 ),
                       e => e.CurrencyId == request.CurrencyId && e.IsActive == true,
                       q => q.OrderByDescending(e => e.EffectiveDate)
                       .ThenByDescending(e=> e.RateId));

            return  Result<IReadOnlyList<ExchangeRateHistoryDto>>.Success(exchangeRates);
        }
    }
}

