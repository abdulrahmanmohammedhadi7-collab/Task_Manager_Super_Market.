using Application.Common.Models;
using Application.DTOs.Lookups;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Lookups.Queries.GetOrderTypes
{
  
    public class GetOrderTypesHandler : IRequestHandler<GetOrderTypesQuery, Result<IReadOnlyList<ReferenceItemDto>>>
    {
        private readonly IGenericRepository<OrderType> _repository;

        public GetOrderTypesHandler(IGenericRepository<OrderType> repository) => _repository = repository;

        public async Task<Result<IReadOnlyList<ReferenceItemDto>>> Handle(GetOrderTypesQuery request, CancellationToken cancellationToken)
        {
            var data = await _repository.GetAllAsync(
                   selector: x => new ReferenceItemDto(
                       x.OrderTypeId,
                       x.TypeName
                   ),
                   predicate: x => x.IsActive
               );

            return Result<IReadOnlyList<ReferenceItemDto>>.Success(data);
        }
    }

}

