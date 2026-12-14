using Application.Common.Models;
using Application.DTOs.Lookups;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;

namespace Application.Features.Lookups.Queries.GetInventoryReasons
{
    public class GetInventoryReasonsHandler : IRequestHandler<GetInventoryReasonsQuery, Result<IReadOnlyList<ReferenceItemDto>>>
    {
        private readonly IGenericRepository<InventoryReason> _repository;
        public GetInventoryReasonsHandler(IGenericRepository<InventoryReason> repository) => _repository = repository;

        public async Task<Result<IReadOnlyList<ReferenceItemDto>>> Handle(GetInventoryReasonsQuery request, CancellationToken cancellationToken)
        {
            var data = await _repository.GetAllAsync(
                selector: x => new ReferenceItemDto
              (
                 x.ReasonTypeId,
                 x.Description ?? x.Code
              ),
                predicate: x => x.IsActive
                   && (!request.ForSalesReturn.HasValue || x.IsSalesReturnAllowed == request.ForSalesReturn.Value)
                   && (!request.ForPurchaseReturn.HasValue || x.IsPurchaseReturnAllowed == request.ForPurchaseReturn.Value));

            return Result<IReadOnlyList<ReferenceItemDto>>.Success(data);
        }
    }
}
