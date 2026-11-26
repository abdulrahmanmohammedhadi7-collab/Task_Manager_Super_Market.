using Application.Common.Models;
using Application.DTOs.Promotions;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;

namespace Application.Features.Promotions.PormotionItems.Queries.GetPromotionItemsByPromoId
{
    public class GetPromotionItemsByPromoIdQueryHandler: IRequestHandler<GetPromotionItemsByPromoIdQuery, Result<IReadOnlyList<PromotionItemDto>>>
    {
        private readonly IGenericRepository<PromotionItem> _itemRepo;

        public GetPromotionItemsByPromoIdQueryHandler(IGenericRepository<PromotionItem> itemRepo)
        {
            _itemRepo = itemRepo;
        }

        public async Task<Result<IReadOnlyList<PromotionItemDto>>> Handle(GetPromotionItemsByPromoIdQuery request,CancellationToken cancellationToken)
        {
            if (request.PromoId <= 0)
                return Result<IReadOnlyList<PromotionItemDto>>.Failure("رقم العرض غير صالح.", 400);

            var items = await _itemRepo.GetAllAsync(
                selector: i => new PromotionItemDto(
                    i.PromoItemID,
                    i.PromoID,
                    i.ProductID,
                    i.Product != null ? i.Product.Name : null,
                    i.CategoryID,
                    i.Category != null ? i.Category.Name : null,
                    i.IsActive
                ),
                predicate: i => i.PromoID == request.PromoId,
                orderBy: q => q.OrderByDescending(i => i.IsActive).ThenBy(i => i.PromoItemID));

            return Result<IReadOnlyList<PromotionItemDto>>.Success(items, 200, "تم جلب عناصر العرض بنجاح.");
        }
    }
}
