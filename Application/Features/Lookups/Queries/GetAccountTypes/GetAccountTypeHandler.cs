using Application.DTOs.Lookups;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Lookups.Queries.GetAccountTypes
{
    public class GetAccountTypeHandler : IRequestHandler<GetAccountTypeQuery, IReadOnlyList<ReferenceItemDto>>
    {
        private readonly IGenericRepository<AccountType> _repository;

        public GetAccountTypeHandler(IGenericRepository<AccountType> repository) => _repository = repository;

        public async Task<IReadOnlyList<ReferenceItemDto>> Handle(GetAccountTypeQuery request, CancellationToken cancellationToken)
        {
            return await _repository.GetAllAsync(
                selector: x => new ReferenceItemDto (x.AccountTypeId,  x.TypeName ),
                predicate: x => x.IsActive == true
            );
        }
    }
}
