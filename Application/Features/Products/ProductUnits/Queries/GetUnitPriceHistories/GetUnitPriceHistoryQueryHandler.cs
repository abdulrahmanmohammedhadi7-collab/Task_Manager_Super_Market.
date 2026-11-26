using Application.Common.Models;
using Application.DTOs.Products_Units;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;

namespace Application.Features.Products.ProductUnits.Queries.GetUnitPriceHistories
{
    public class GetUnitPriceHistoryQueryHandler: IRequestHandler<GetUnitPriceHistoryQuery, Result<IReadOnlyList<ProductPriceHistoryItemDto>>>
    {
        private readonly IGenericRepository<ProductPriceHistory> _historyRepo;
        private readonly IGenericRepository<ProductUnit> _unitRepo;

        public GetUnitPriceHistoryQueryHandler(
            IGenericRepository<ProductPriceHistory> historyRepo,
            IGenericRepository<ProductUnit> unitRepo)
        {
            _historyRepo = historyRepo;
            _unitRepo = unitRepo;
        }

        public async Task<Result<IReadOnlyList<ProductPriceHistoryItemDto>>> Handle(
            GetUnitPriceHistoryQuery request, CancellationToken cancellationToken)
        {
            if (request.UnitId <= 0)
                return Result<IReadOnlyList<ProductPriceHistoryItemDto>>.Failure("رقم وحدة المنتج غير صالح.", 400);

            if (!await _unitRepo.AnyAsync(u => u.UnitId == request.UnitId))
                return Result<IReadOnlyList<ProductPriceHistoryItemDto>>.Failure("وحدة المنتج المطلوبة غير موجودة.", 404);

            var history = await _historyRepo.GetAllAsync(
                selector: h => new ProductPriceHistoryItemDto(
                    h.HistoryId,
                    h.UnitId,
                    h.EffectivePrice,
                    h.EffectiveCost,
                    h.ChangeDate,
                    h.EndDate,
                    h.IsCurrent,
                    h.CreatedByNavigation.Username
                ),
                predicate: h => h.UnitId == request.UnitId && h.IsActive,
                orderBy: q => q.OrderByDescending(h => h.ChangeDate).ThenByDescending(h => h.HistoryId));

            return Result<IReadOnlyList<ProductPriceHistoryItemDto>>.Success(history, 200, "تم جلب سجل أسعار وتكاليف الوحدة بنجاح.");
        }
    }
}
