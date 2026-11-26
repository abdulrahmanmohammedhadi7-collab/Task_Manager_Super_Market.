using Application.Common.Models;
using Application.DTOs;
using Application.DTOs.FinancialAccounts;
using Application.Interfaces.Persistence;
using Domain.Entities;
using Domain.Entities_Views;
using MediatR;


namespace Application.Features.FinancialAccounts.Queries.GetAccounts
{

    public class GetFinancialAccountsQueryHandler : IRequestHandler<GetFinancialAccountsQuery, Result<IReadOnlyList<FinancialAccountDetailsDto>>>
    {
        private readonly IGenericRepository<ViewFinancialAccountDetail> _viewRepo;
        public GetFinancialAccountsQueryHandler(IGenericRepository<ViewFinancialAccountDetail> viewRepo) => _viewRepo = viewRepo;

        public async Task<Result<IReadOnlyList<FinancialAccountDetailsDto>>> Handle(
            GetFinancialAccountsQuery request, CancellationToken cancellationToken)
        {
            var list = await _viewRepo.GetAllAsync(
                selector: v => new FinancialAccountDetailsDto(
                    v.AccountId, v.AccountName, v.AccountTypeId, v.AccountTypeName,
                    v.BaseCurrencyId, v.CurrencyCode, v.IsSystem, v.IsActive,
                    v.TotalIn, v.TotalOut, v.NetBalance,
                    v.CreatedAt, v.CreatedBy, v.LastModified, v.UserModified,
                    v.DeactivatedByUserId, v.DeactivatedDate),
                predicate: v =>
                    (!request.IsActive.HasValue || v.IsActive == request.IsActive.Value)
                    && (!request.AccountTypeId.HasValue || request.AccountTypeId.Value <= 0 || v.AccountTypeId == request.AccountTypeId.Value),
                orderBy: q => q.OrderByDescending(v => v.IsSystem).ThenBy(v => v.AccountId));

            return Result<IReadOnlyList<FinancialAccountDetailsDto>>.Success(list, 200, "تم جلب الحسابات المالية وأرصدتها بنجاح.");
        }
    }
}
