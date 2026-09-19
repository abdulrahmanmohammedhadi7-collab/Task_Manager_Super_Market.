using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces.Repositories;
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

            var productDetails = await _productRepo.GetAsync(
               predicate: u => u.ProductId == request.ProductId,

               selector: p => new ProductDetailsDto
               {
                   ProductId = p.ProductId,
                   Name = p.Name,
                   CategoryId = p.CategoryId,
                   CategoryName = p.Category != null ? p.Category.Name : "غير محدد",
                   SupplierId = p.SupplierId,
                   SupplierName = p.Supplier != null ? p.Supplier.Name : null,
                   TaxClassId = p.TaxClassId,
                   TaxClassName = p.TaxClass.ClassName,
                   MinStockLevel = p.MinStockLevel,
                   ImagePath = p.ImagePath,
                   IsReturnable = p.IsReturnable,
                   IsQuickItem = p.IsQuickItem,
                   IsActive = p.IsActive,

                   CreatedAt = p.CreatedAt,
                   CreatedByUsername = p.CreatedByNavigation.Username,
                   LastModified = p.LastModified,
                   ModifiedByUsername = p.UserModifiedNavigation.Username,
                   DeactivatedDate = p.DeactivatedDate,
                   DeactivatedByUsername = p.DeactivatedByUser != null ? p.DeactivatedByUser.Username : null,


                   Units = p.ProductUnits
                         .Where(u => u.IsActive == true)
                         .Select(u => new ProductUnitSummaryDto
                         {
                             UnitId = u.UnitId,
                             UnitName = u.UnitName,
                             Barcode = u.Barcode,
                             PiecesPerUnit = u.PiecesPerUnit,
                             CurrencySymbol = u.Currency.Symbol,
                             SalePrice = u.SalePrice
                         }).ToArray()
               });

            if (productDetails == null)
                return Result<ProductDetailsDto>.Failure("لا يمكن جلب بيانات المنتج لانه غير موجود", 404);

            return Result<ProductDetailsDto>.Success(productDetails);
        }
    }
}
