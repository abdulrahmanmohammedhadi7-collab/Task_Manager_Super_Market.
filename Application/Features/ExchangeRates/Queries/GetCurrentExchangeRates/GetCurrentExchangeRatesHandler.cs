using Application.DTOs;
using Application.Interfaces;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.ExchangeRates.Queries.GetCurrentExchangeRates
{
    public class GetCurrentExchangeRatesHandler : IRequestHandler<GetCurrentExchangeRatesQuery, IReadOnlyList<CurrentExchangeRateDto>>
    {
        private readonly IExchangeRateRepository _repo;
        public GetCurrentExchangeRatesHandler(IExchangeRateRepository repo) => _repo = repo;

        public async Task<IReadOnlyList<CurrentExchangeRateDto>> Handle(GetCurrentExchangeRatesQuery request, CancellationToken cancellationToken)
        {
            //“هات لي كل العملات النشطة + آخر سعر صرف فعّال لكل عملة”
            return await _repo.GetCurrentRatesDtoAsync();
        }
    }
}

