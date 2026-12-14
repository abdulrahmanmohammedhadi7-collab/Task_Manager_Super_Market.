using Application.Common.Models;
using Application.DTOs.Lookups;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Lookups.Queries.GetPaymentStatuses
{
    public class GetPaymentStatusesHandler : IRequestHandler<GetPaymentStatusesQuery, Result<IReadOnlyList<ReferenceItemDto>>>
    {
        private readonly IGenericRepository<PaymentStatus> _repository;
        public GetPaymentStatusesHandler(IGenericRepository<PaymentStatus> repository) => _repository = repository;

        public async Task<Result<IReadOnlyList<ReferenceItemDto>>> Handle(GetPaymentStatusesQuery request, CancellationToken cancellationToken)
        {
            var data = await _repository.GetAllAsync(
                       selector: x => new ReferenceItemDto(
                                 x.PaymentStatusId,
                                 x.StatusName),
                       predicate: x => x.IsActive);

            return Result<IReadOnlyList<ReferenceItemDto>>.Success(data);
        }
    }
}
