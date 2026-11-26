using Application.Common.Models;
using Application.DTOs.FinancialAccounts;
using Application.Interfaces.Persistence;
using Domain.Entities_Views;
using MediatR;


namespace Application.Features.FinancialAccounts.Queries.GetFinancialAccountById
{

    public class GetFinancialAccountByIdQueryHandler
        : IRequestHandler<GetFinancialAccountByIdQuery, Result<FinancialAccountDetailsDto>>
    {
        private readonly IGenericRepository<ViewFinancialAccountDetail> _viewRepo;
        public GetFinancialAccountByIdQueryHandler(IGenericRepository<ViewFinancialAccountDetail> viewRepo) => _viewRepo = viewRepo;

        public async Task<Result<FinancialAccountDetailsDto>> Handle(
            GetFinancialAccountByIdQuery request, CancellationToken cancellationToken)
        {
            if (request.AccountId <= 0)
                return Result<FinancialAccountDetailsDto>.Failure("رقم الحساب المالي غير صالح.", 400);

            var dto = await _viewRepo.GetAsync(
                predicate: v => v.AccountId == request.AccountId,
                selector: v => new FinancialAccountDetailsDto(
                    v.AccountId, v.AccountName, v.AccountTypeId, v.AccountTypeName,
                    v.BaseCurrencyId, v.CurrencyCode, v.IsSystem, v.IsActive,
                    v.TotalIn, v.TotalOut, v.NetBalance,
                    v.CreatedAt, v.CreatedBy, v.LastModified, v.UserModified,
                    v.DeactivatedByUserId, v.DeactivatedDate));

            if (dto == null)
                return Result<FinancialAccountDetailsDto>.Failure("الحساب المالي غير موجود.", 404);

            return Result<FinancialAccountDetailsDto>.Success(dto, 200, "تم جلب تفاصيل الحساب المالي بنجاح.");
        }
    }
}
