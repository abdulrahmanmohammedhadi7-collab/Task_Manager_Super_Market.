using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.FinancialAccounts.Queries.GetAccounts
{
    public class GetAccountsHandler : IRequestHandler<GetAccountsQuery, IReadOnlyList<AccountSummaryDto>>
    {
        private readonly IGenericRepository<FinancialAccount>  _repository;

        public GetAccountsHandler(IGenericRepository<FinancialAccount> repository)
        {
            _repository = repository;
        }

        public async Task<IReadOnlyList<AccountSummaryDto>> Handle(GetAccountsQuery request, CancellationToken cancellationToken)
        {
            return await _repository.GetAllAsync(a => new AccountSummaryDto
            {
                AccountId = a.AccountId,
                AccountName = a.AccountName,
                AccountTypeName = a.AccountType.TypeName,
                CurrencyCode = a.BaseCurrency.CurrencyCode,
                CurrentBalance = a.CurrentBalance,
                IsActive = a.IsActive


            });
        }
    }
}
