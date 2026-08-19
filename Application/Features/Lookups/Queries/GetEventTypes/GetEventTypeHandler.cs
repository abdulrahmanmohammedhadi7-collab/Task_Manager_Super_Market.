using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.Lookups.Queries.GetEventTypes
{
    public class GetEventTypeHandler : IRequestHandler<GetEventTypeQuery, IReadOnlyList<ReferenceItemDto>>
    {
        private readonly IGenericRepository<EventType> _repository;
        public GetEventTypeHandler(IGenericRepository<EventType> repository) => _repository = repository;

        public async Task<IReadOnlyList<ReferenceItemDto>> Handle(GetEventTypeQuery request, CancellationToken cancellationToken)
        {
            return await _repository.GetAllAsync(             
                selector: x => new ReferenceItemDto { Id = x.EventTypeId, Name = x.Code },
                  predicate: x => x.IsActive == true
            );
        }
    }
}
