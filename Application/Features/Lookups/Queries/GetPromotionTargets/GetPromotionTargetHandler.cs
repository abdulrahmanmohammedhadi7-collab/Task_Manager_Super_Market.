using Application.Common.Models;
using Application.DTOs.Lookups;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Lookups.Queries.GetPromotionTargets
{
    public class GetPromotionTargetHandler : IRequestHandler<GetPromotionTargetQuery, Result<IReadOnlyList<ReferenceItemDto>>>
    {
        private readonly IGenericRepository<PromotionTarget> _repository;
        public GetPromotionTargetHandler(IGenericRepository<PromotionTarget> repository) => _repository = repository;

        public async Task<Result<IReadOnlyList<ReferenceItemDto>>> Handle(GetPromotionTargetQuery request, CancellationToken cancellationToken)
        {
            var data = await _repository.GetAllAsync(
                       selector: x => new ReferenceItemDto(
                                 x.TargetId,
                                 x.TargetName),
                       predicate: x => x.IsActive);

            return Result<IReadOnlyList<ReferenceItemDto>>.Success(data);
        }
    }
}
