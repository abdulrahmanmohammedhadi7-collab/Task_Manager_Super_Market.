
using Application.DTOs;
using Application.Interfaces;
using MediatR;

namespace Application.Features.TaxClass.TaxRateHistory.Queries.GetTaxRateHistory
{
    public class GetTaxRateHistoryHandler : IRequestHandler<GetTaxRateHistoryQuery, IReadOnlyList<TaxRateDto>>
    {
        protected readonly IGenericRepository<Domain.Entities.TaxRateHistory> _rateRepo;

        public GetTaxRateHistoryHandler(IGenericRepository<Domain.Entities.TaxRateHistory>  rateRepo )
        {
            _rateRepo = rateRepo;
        }

        public async Task<IReadOnlyList<TaxRateDto>> Handle(GetTaxRateHistoryQuery request, CancellationToken cancellationToken)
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
                }, predicate: r => r.TaxClassId == request.TaxClassId
                 ,  orderBy: q => q.OrderByDescending(r => r.EffectiveDate));
        }
    }
}

