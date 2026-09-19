
using Application.DTOs;
using Application.Interfaces;
using MediatR;

namespace Application.Features.TaxClass.Queries.GetTaxClasses
{
    public class GetTaxClassesHandler : IRequestHandler<GetTaxClassesQuery, IReadOnlyList<TaxClassDto>>
    {

        private readonly IGenericRepository<Domain.Entities.TaxClass> _repository;

        public GetTaxClassesHandler(IGenericRepository<Domain.Entities.TaxClass> repository)
        {
            _repository = repository;
        }


        public async Task<IReadOnlyList<TaxClassDto>> Handle(GetTaxClassesQuery request, CancellationToken cancellationToken)
        {
            return await _repository.GetAllAsync( t => new TaxClassDto
             {
                 TaxClassId = t.TaxClassId,
                 ClassName = t.ClassName,
                 CalculationType = t.CalculationType,
                 DefaultRate = t.DefaultRate,
                 Description = t.Description,
                 IsActive = t.IsActive
             });
        }
    }
}
