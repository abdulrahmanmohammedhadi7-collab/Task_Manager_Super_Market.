
using Application.DTOs;
using Application.Interfaces;
using MediatR;

namespace Application.Features.TaxClass.TaxRateHistory.Queries.GetCurrentTaxRates
{
    public class GetCurrentTaxRatesHandler : IRequestHandler<GetCurrentTaxRatesQuery, IReadOnlyList<TaxRateDto>>
    {
        protected readonly IGenericRepository<Domain.Entities.TaxRateHistory> _rateRepo;

        public GetCurrentTaxRatesHandler(IGenericRepository<Domain.Entities.TaxRateHistory> rateRepo)
        {
            _rateRepo = rateRepo;
        }

         public async Task<IReadOnlyList<TaxRateDto>> Handle(GetCurrentTaxRatesQuery request, CancellationToken cancellationToken)
        {

            return await _rateRepo.GetAllAsync(
                selector: r => new TaxRateDto
                {
                    TaxRateId = r.TaxRateId,
                    ClassName = r.TaxClass.ClassName, 
                    RatePercentage = r.RatePercentage,
                    EffectiveDate = r.EffectiveDate,
                    EndDate = r.EndDate, 
                    IsCurrent = r.IsCurrent,
                    IsActive = r.IsActive
                }
                , predicate: r => r.IsCurrent == true && r.IsActive == true && r.TaxClass.IsActive == true);
        }
    }
}
