using Application.Common.Models;
using Application.DTOs.Lookups;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Lookups.Queries.GetAccountTypes
{
    public class GetAccountTypeHandler : IRequestHandler<GetAccountTypeQuery, Result<IReadOnlyList<ReferenceItemDto>>>
    {
        private readonly IGenericRepository<AccountType> _repository;

        public GetAccountTypeHandler(IGenericRepository<AccountType> repository) => _repository = repository;

        public async Task<Result<IReadOnlyList<ReferenceItemDto>>> Handle(GetAccountTypeQuery request, CancellationToken cancellationToken)
        {
            var data = await _repository.GetAllAsync(
                 selector: x => new ReferenceItemDto(x.AccountTypeId, x.TypeName),
                 predicate: x => x.IsActive == true);

            return Result<IReadOnlyList<ReferenceItemDto>>.Success(data);
        }
    }
}
