using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.Currencies.Queries.GetBaseCurrency
{
    public class GetBaseCurrencyHandler : IRequestHandler<GetBaseCurrencyQuery, Result<CurrencyDto>>
    {
        private readonly IGenericRepository<Currency> _repository;

        public GetBaseCurrencyHandler(IGenericRepository<Currency> repository)
        {
            _repository = repository;
        }

        public async Task<Result<CurrencyDto>> Handle(GetBaseCurrencyQuery request, CancellationToken cancellationToken)
        {
            var baseCurrency = await _repository.GetAsync(
                predicate: c => c.IsBase == true,
                
                selector: u => new CurrencyDto
                {
                    CurrencyId = u.CurrencyId,
                    CurrencyCode = u.CurrencyCode,
                    CurrencyName = u.CurrencyName,
                    Symbol = u.Symbol,
                    IsBase = u.IsBase,
                    IsActive = u.IsActive

                });

            if (baseCurrency == null)
              return Result<CurrencyDto>.Failure("لا توجد عملة أساسية مُعرفة في النظام! يرجى مراجعة الإدارة.",404);

            return Result<CurrencyDto>.Success(baseCurrency);

        }
    }
}
