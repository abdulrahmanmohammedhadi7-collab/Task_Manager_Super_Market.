
using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces.Persistence;
using MediatR;

namespace Application.Features.TaxClass.Queries.GetTaxClasses
{

    public class GetTaxClassesQueryHandler : IRequestHandler<GetTaxClassesQuery, Result<IReadOnlyList<TaxClassDto>>>
    {
        private readonly IGenericRepository<Domain.Entities.TaxClass> _repository;
        public GetTaxClassesQueryHandler(IGenericRepository<Domain.Entities.TaxClass> repository) => _repository = repository;

        public async Task<Result<IReadOnlyList<TaxClassDto>>> Handle(
            GetTaxClassesQuery request, CancellationToken cancellationToken)
        {
            var list = await _repository.GetAllAsync(
                     selector: t => new TaxClassDto(
                         t.TaxClassId,
                         t.ClassName,
                         t.CalculationType,
                         t.DefaultRate,
                         t.Description,
                         t.IsActive,
                         t.IsSystem),
        predicate: request.IsActive.HasValue ? t => t.IsActive == request.IsActive.Value : null,
                orderBy: q => q.OrderBy(t => t.TaxClassId));

            return Result<IReadOnlyList<TaxClassDto>>.Success(list, 200, "تم جلب الفئات الضريبية بنجاح.");
        }
    }
}
