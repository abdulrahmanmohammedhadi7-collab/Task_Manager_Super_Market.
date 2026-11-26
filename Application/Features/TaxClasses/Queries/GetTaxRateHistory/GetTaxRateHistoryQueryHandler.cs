using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces.Persistence;
using MediatR;

namespace Application.Features.TaxClasses.Queries.GetTaxRateHistory
{

    public class GetTaxRateHistoryQueryHandler : IRequestHandler<GetTaxRateHistoryQuery, Result<IReadOnlyList<TaxRateDto>>>
    {
        private readonly IGenericRepository<Domain.Entities.TaxRateHistory> _rateRepo;
        public GetTaxRateHistoryQueryHandler(IGenericRepository<Domain.Entities.TaxRateHistory> rateRepo) => _rateRepo = rateRepo;

        public async Task<Result<IReadOnlyList<TaxRateDto>>> Handle(
            GetTaxRateHistoryQuery request, CancellationToken cancellationToken)
        {
            if (request.TaxClassId <= 0)
                return Result<IReadOnlyList<TaxRateDto>>.Failure("رقم الفئة الضريبية غير صالح.", 400);

            var history = await _rateRepo.GetAllAsync(
               selector: r => new TaxRateDto(
                         r.TaxRateId,
                         r.TaxClass.ClassName,
                         r.RatePercentage,
                         r.EffectiveDate,
                         r.EndDate,
                         r.IsCurrent,
                         r.IsActive),
                predicate: r => r.TaxClassId == request.TaxClassId,
                orderBy: q => q.OrderByDescending(r => r.EffectiveDate).ThenByDescending(r => r.TaxRateId));

            return Result<IReadOnlyList<TaxRateDto>>.Success(history, 200, "تم جلب سجل نسب الضريبة بنجاح.");
        }
    }
}

