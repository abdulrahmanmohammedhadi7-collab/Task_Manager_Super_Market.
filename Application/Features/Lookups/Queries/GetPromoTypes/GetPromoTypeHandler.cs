using Application.DTOs.Lookups;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Lookups.Queries.GetPromoTypes
{
    public class GetPromoTypeHandler : IRequestHandler<GetPromoTypeQuery, IReadOnlyList<ReferenceItemDto>>
    {
        private readonly IGenericRepository<PromoType> _repository;
        public GetPromoTypeHandler(IGenericRepository<PromoType> repository) => _repository = repository;

        public async Task<IReadOnlyList<ReferenceItemDto>> Handle(GetPromoTypeQuery request, CancellationToken cancellationToken)
        {
            return await _repository.GetAllAsync(             
                selector: x => new ReferenceItemDto ( x.PromoTypeId, x.TypeName ),
                predicate: x => x.IsActive == true
            );
        }
    }
}
