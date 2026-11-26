using Application.DTOs.Lookups;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Lookups.Queries.GetPaymentStatuses
{
    public class GetPaymentStatusesHandler : IRequestHandler<GetPaymentStatusesQuery, IReadOnlyList<ReferenceItemDto>>
    {
        private readonly IGenericRepository<PaymentStatus> _repository;
        public GetPaymentStatusesHandler(IGenericRepository<PaymentStatus> repository) => _repository = repository;

        public async Task<IReadOnlyList<ReferenceItemDto>> Handle(GetPaymentStatusesQuery request, CancellationToken cancellationToken)
        {
            return await _repository.GetAllAsync(
                selector: x => new ReferenceItemDto ( x.PaymentStatusId, x.StatusName ),
                predicate: x => x.IsActive == true
            );
        }
    }
}
