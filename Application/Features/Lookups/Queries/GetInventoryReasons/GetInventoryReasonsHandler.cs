using Application.DTOs.Lookups;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;

namespace Application.Features.Lookups.Queries.GetInventoryReasons
{
    public class GetInventoryReasonsHandler : IRequestHandler<GetInventoryReasonsQuery, IReadOnlyList<ReferenceItemDto>>
    {
        private readonly IGenericRepository<InventoryReason> _repository;
        public GetInventoryReasonsHandler(IGenericRepository<InventoryReason> repository) => _repository = repository;

        public async Task<IReadOnlyList<ReferenceItemDto>> Handle(GetInventoryReasonsQuery request, CancellationToken cancellationToken)
        {
            return await _repository.GetAllAsync(
                selector: x => new ReferenceItemDto
                (
                     x.ReasonTypeId,
                     x.Description ?? x.Code
                ),
                predicate: x => x.IsActive
                    && (!request.ForSalesReturn.HasValue || x.IsSalesReturnAllowed == request.ForSalesReturn.Value)
                    && (!request.ForPurchaseReturn.HasValue || x.IsPurchaseReturnAllowed == request.ForPurchaseReturn.Value)
            );
        }
    }
}
