using Application.DTOs.Lookups;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Lookups.Queries.GetPromotionTargets
{
    public class GetPromotionTargetHandler : IRequestHandler<GetPromotionTargetQuery, IReadOnlyList<ReferenceItemDto>>
    {
        private readonly IGenericRepository<PromotionTarget> _repository;
        public GetPromotionTargetHandler(IGenericRepository<PromotionTarget> repository) => _repository = repository;

        public async Task<IReadOnlyList<ReferenceItemDto>> Handle(GetPromotionTargetQuery request, CancellationToken cancellationToken)
        {
            return await _repository.GetAllAsync(
                selector: x => new ReferenceItemDto ( x.TargetId, x.TargetName ),
                predicate: x => x.IsActive == true
            );
        }
    }
}
