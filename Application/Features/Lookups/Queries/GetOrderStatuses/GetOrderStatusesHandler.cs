using Application.Common.Models;
using Application.DTOs.Lookups;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Lookups.Queries.GetOrderStatuses
{
    public class GetOrderStatueseHandler : IRequestHandler<GetOrderStatusesQuery, Result<IReadOnlyList<ReferenceItemDto>>>
    {
        private readonly IGenericRepository<OrderStatus> _repository;
        public GetOrderStatueseHandler(IGenericRepository<OrderStatus> repository) => _repository = repository;

        public async Task<Result<IReadOnlyList<ReferenceItemDto>>> Handle(GetOrderStatusesQuery request, CancellationToken cancellationToken)
        {
            var data = await _repository.GetAllAsync(
                  selector: x => new ReferenceItemDto(
                            x.OrderStatusId,
                            x.StatusName),
                  predicate: x => x.IsActive);

            return Result<IReadOnlyList<ReferenceItemDto>>.Success(data);
        }
    }
}
