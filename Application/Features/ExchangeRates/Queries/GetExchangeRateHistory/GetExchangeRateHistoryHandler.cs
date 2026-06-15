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

namespace Application.Features.ExchangeRates.Queries.GetExchangeRateHistory
{
    public class GetExchangeRateHistoryHandler : IRequestHandler<GetExchangeRateHistoryQuery, IReadOnlyList<ExchangeRateHistoryDto>>
    {
        private readonly IExchangeRateRepository _repo;
        public GetExchangeRateHistoryHandler(IExchangeRateRepository repo) => _repo = repo;

        public async Task<IReadOnlyList<ExchangeRateHistoryDto>> Handle(GetExchangeRateHistoryQuery request, CancellationToken cancellationToken)
        {
          var currency = _repo.GetByIdAsync(request.CurrencyId);
            if(currency == null) 
                throw new NotFoundException(nameof(Currency), request.CurrencyId);

            //📜 "سجل كامل لتغيرات سعر الصرف لعملة معينة مع المستخدم والتواريخ"
            return await _repo.GetRateHistoryDtoAsync(request.CurrencyId);
        }
    }
}

