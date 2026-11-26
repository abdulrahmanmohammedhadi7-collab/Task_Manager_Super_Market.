using Application.DTOs.Lookups;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Lookups.Queries.GetOrderStatuses
{
    public class GetOrderStatueseHandler : IRequestHandler<GetOrderStatusesQuery, IReadOnlyList<ReferenceItemDto>>
    {
        private readonly IGenericRepository<OrderStatus> _repository;
        public GetOrderStatueseHandler(IGenericRepository<OrderStatus> repository) => _repository = repository;

        public async Task<IReadOnlyList<ReferenceItemDto>> Handle(GetOrderStatusesQuery request, CancellationToken cancellationToken)
        {
            return await _repository.GetAllAsync(
                selector: x => new ReferenceItemDto ( x.OrderStatusId,  x.StatusName ),
                predicate: x => x.IsActive == true
            );
        }
    }
}
