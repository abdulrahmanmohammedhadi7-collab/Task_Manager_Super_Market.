using Application.Common.Models;
using Application.DTOs.Products_Units;
using Application.Interfaces.Persistence;
using MediatR;

namespace Application.Features.Products.Queries.GetQuickItems
{
        public class GetQuickItemsQueryHandler : IRequestHandler<GetQuickItemsQuery, Result<IReadOnlyList<QuickItemDto>>>
        {
            private readonly IProductRepository _productRepo;
            public GetQuickItemsQueryHandler(IProductRepository productRepo) => _productRepo = productRepo;

            public async Task<Result<IReadOnlyList<QuickItemDto>>> Handle(
                GetQuickItemsQuery request, CancellationToken cancellationToken)
            {
                var raw = await _productRepo.GetAllAsync(
                    selector: p => new
                    {
                        p.ProductId,
                        p.Name,
                        p.ImagePath,
                        BaseUnit = p.ProductUnits
                            .Where(u => u.PiecesPerUnit == 1m && u.IsActive)
                            .Select(u => new
                            {
                                u.UnitId,
                                u.UnitName,
                                u.Barcode,
                                u.SalePrice,
                                u.CurrencyId,
                                CurrencySymbol = u.Currency.Symbol
                            })
                            .FirstOrDefault()
                    },
                    predicate: p => p.IsActive && p.IsQuickItem,
                    orderBy: q => q.OrderBy(p => p.Name));

                var items = raw
                    .Where(x => x.BaseUnit != null)
                    .Select(x => new QuickItemDto(
                        x.ProductId,
                        x.Name,
                        x.ImagePath,
                        x.BaseUnit!.UnitId,
                        x.BaseUnit.UnitName,
                        x.BaseUnit.Barcode,
                        x.BaseUnit.SalePrice,
                        x.BaseUnit.CurrencyId,
                        x.BaseUnit.CurrencySymbol
                    ))
                    .ToList();

                return Result<IReadOnlyList<QuickItemDto>>.Success(items, 200, "تم جلب الأصناف السريعة بنجاح.");
            }
        }
}

