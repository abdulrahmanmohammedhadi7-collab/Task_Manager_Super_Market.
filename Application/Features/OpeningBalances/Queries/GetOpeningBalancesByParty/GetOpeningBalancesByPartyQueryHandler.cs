using Application.Common.Models;
using Application.DTOs.OpeningBalances;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.OpeningBalances.Queries.GetOpeningBalancesByParty
{
    public class GetOpeningBalancesByPartyQueryHandler
    : IRequestHandler<GetOpeningBalancesByPartyQuery, Result<IReadOnlyList<OpeningBalanceItemDto>>>
    {
        private readonly IGenericRepository<OpeningBalance> _openingRepo;
        private readonly IGenericRepository<PaymentAllocation> _allocationRepo;

        public GetOpeningBalancesByPartyQueryHandler(
            IGenericRepository<OpeningBalance> openingRepo,
            IGenericRepository<PaymentAllocation> allocationRepo)
        {
            _openingRepo = openingRepo;
            _allocationRepo = allocationRepo;
        }

        public async Task<Result<IReadOnlyList<OpeningBalanceItemDto>>> Handle(
            GetOpeningBalancesByPartyQuery request,
            CancellationToken cancellationToken)
        {
            bool hasCustomer = request.CustomerId.HasValue && request.CustomerId.Value > 0;
            bool hasSupplier = request.SupplierId.HasValue && request.SupplierId.Value > 0;

            if (hasCustomer == hasSupplier)
                return Result<IReadOnlyList<OpeningBalanceItemDto>>.Failure(
                    "يرجى تحديد إما رقم العميل أو رقم المورد فقط.", 400);

            var balances = await _openingRepo.GetAllAsync(
                selector: ob => new
                {
                    ob.BalanceId,
                    ob.CustomerId,
                    ob.SupplierId,
                    ob.CurrencyId,
                    CurrencyCode = ob.Currency.CurrencyCode,
                    ob.Amount,
                    ob.IsActive,
                    ob.CreatedAt
                },
                predicate: ob =>
                    (hasCustomer ? ob.CustomerId == request.CustomerId!.Value : ob.SupplierId == request.SupplierId!.Value)
                    && (!request.IsActive.HasValue || ob.IsActive == request.IsActive.Value),
                orderBy: q => q.OrderByDescending(ob => ob.IsActive).ThenBy(ob => ob.CurrencyId));

            if (balances.Count == 0)
                return Result<IReadOnlyList<OpeningBalanceItemDto>>.Success(
                    Array.Empty<OpeningBalanceItemDto>(), 200, "لا توجد أرصدة افتتاحية مسجلة.");

            var balanceIds = balances.Select(b => b.BalanceId).ToList();

            var paidRows = await _allocationRepo.GetAllAsync(
                selector: a => new { BalanceId = a.OpeningBalanceID!.Value, a.AllocatedAmount },
                predicate: a => a.OpeningBalanceID.HasValue
                             && balanceIds.Contains(a.OpeningBalanceID.Value)
                             && a.IsActive
                             && a.CashTransaction.IsActive
                             && a.PaymentBatch.IsActive
                             && (hasCustomer
                                 ? (a.CashTransaction.IsIncome && a.CashTransaction.CashFlowDirection == CashFlowDirections.In)
                                 : (!a.CashTransaction.IsIncome && a.CashTransaction.CashFlowDirection == CashFlowDirections.Out)));

            var paidMap = paidRows
                .GroupBy(x => x.BalanceId)
                .ToDictionary(g => g.Key, g => MoneyCalculator.RoundDecimal(g.Sum(x => x.AllocatedAmount)));

            var result = balances.Select(b =>
            {
                paidMap.TryGetValue(b.BalanceId, out decimal paidAmount);
                decimal remaining = Math.Max(0m, MoneyCalculator.RoundDecimal(b.Amount - paidAmount));

                return new OpeningBalanceItemDto(
                    b.BalanceId,
                    b.CustomerId,
                    b.SupplierId,
                    b.CurrencyId,
                    b.CurrencyCode,
                    b.Amount,
                    paidAmount,
                    remaining,
                    b.IsActive,
                    b.CreatedAt
                );
            }).ToList();

            return Result<IReadOnlyList<OpeningBalanceItemDto>>.Success(result, 200, "تم جلب الأرصدة الافتتاحية بنجاح.");
        }
    }
}
