using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Products.Queries.GetProductById
{
    public class GetProductByIdHandler : IRequestHandler<GetProductByIdQuery, Result<ProductDetailsDto>>
    {
        private readonly IProductRepository _productRepo;

        public GetProductByIdHandler(IProductRepository productRepo)
        {
            _productRepo = productRepo;
        }

        public async Task<Result<ProductDetailsDto>> Handle(GetProductByIdQuery request, CancellationToken cancellationToken)
        {
            if (request.ProductId <= 0)
               return Result<ProductDetailsDto>.Failure("معرف المنتج غير صالح", 400);

            var productDetails = await _productRepo.GetAsync(
               predicate: u => u.ProductId == request.ProductId,

               selector: p => new ProductDetailsDto(
                               p.ProductId,
                               p.Name,
                               p.Category != null ? p.CategoryId : 0,
                               p.Category != null ? p.Category.Name : "غير محدد",
                               p.SupplierId,
                               p.Supplier != null ? p.Supplier.Name : null,
                               p.TaxClassId,
                               p.TaxClass.ClassName,
                               p.MinStockLevel,
                               p.ImagePath,
                               p.IsReturnable,
                               p.IsQuickItem,
                               p.IsActive,

                               p.CreatedAt,
                               p.CreatedByNavigation.Username,
                               p.LastModified,
                               p.UserModifiedNavigation.Username,
                               p.DeactivatedDate,
                               p.DeactivatedByUser != null ? p.DeactivatedByUser.Username : null,

                               p.ProductUnits
                               .Where(u => u.IsActive)
                               .Select(u => new ProductUnitSummaryDto(
                                    u.UnitId,
                                    u.UnitName,
                                    u.Barcode,
                                    u.PiecesPerUnit,
                                    u.Currency.Symbol,
                                    u.SalePrice
                                          ))
                                .ToArray()
                                           ));

            if (productDetails == null)
                return Result<ProductDetailsDto>.Failure("لا يمكن جلب بيانات المنتج لانه غير موجود", 404);

            return Result<ProductDetailsDto>.Success(productDetails);
        }
    }
}
